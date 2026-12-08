using System.Security.Cryptography;
using System.Text;
using Kotoba.Application.Authentication.Interfaces;
using Kotoba.Application.Authentication.Shared;
using Kotoba.Infrastructure.Identity;
using Kotoba.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Kotoba.Infrastructure.Authentication;

public sealed class AuthenticationSessions(KotobaDbContext context, UserManager<ApplicationUser> users, JwtTokenIssuer issuer, IOptions<RefreshSessionOptions> options) : IAuthenticationSessions
{
    private const string StampProvider = "Kotoba.SessionStamp";

    public async Task<SessionResult> LoginAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = users.NormalizeEmail(email);
        var userId = await context.Users.AsNoTracking()
            .Where(user => user.NormalizedEmail == normalizedEmail)
            .Select(user => (Guid?)user.Id).SingleOrDefaultAsync(cancellationToken);
        if (userId is null) return SessionResult.InvalidCredentials();

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var user = await LockUserAsync(userId.Value, cancellationToken);
        if (!CanAuthenticate(user)) return SessionResult.InvalidCredentials();

        if (!await users.CheckPasswordAsync(user!, password))
        {
            if (user!.LockoutEnabled) EnsureSuccess(await users.AccessFailedAsync(user));
            await transaction.CommitAsync(cancellationToken);
            return SessionResult.InvalidCredentials();
        }

        EnsureSuccess(await users.ResetAccessFailedCountAsync(user!));
        var result = await CreateForUserAsync(user!, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    // Caller owns the transaction and holds the user row lock (or just inserted the user).
    internal async Task<SessionResult> CreateForUserAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        var familyId = Guid.NewGuid();
        var rawToken = NewToken();
        var refresh = NewRefresh(user!.Id, familyId, rawToken, DateTime.UtcNow.AddDays(options.Value.LifetimeDays));
        context.RefreshTokens.Add(refresh);
        context.UserTokens.Add(new IdentityUserToken<Guid>
        {
            UserId = user.Id, LoginProvider = StampProvider, Name = familyId.ToString("N"),
            Value = user.SecurityStamp ?? throw new InvalidOperationException("User security stamp is missing.")
        });
        await context.SaveChangesAsync(cancellationToken);
        var response = await issuer.CreateAsync(user, familyId);
        return SessionResult.Success(response, rawToken, refresh.ExpiresAt);
    }

    public async Task<SessionResult> RefreshAsync(string? token, CancellationToken cancellationToken = default)
    {
        var hash = HashIfValid(token);
        if (hash is null) return SessionResult.InvalidSession();
        var userId = await context.RefreshTokens.AsNoTracking().Where(row => row.TokenHash == hash)
            .Select(row => (Guid?)row.UserId).SingleOrDefaultAsync(cancellationToken);
        if (userId is null) return SessionResult.InvalidSession();

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var user = await LockUserAsync(userId.Value, cancellationToken);
        var current = await context.RefreshTokens.SingleOrDefaultAsync(row => row.TokenHash == hash, cancellationToken);
        if (current is null) return SessionResult.InvalidSession();

        var stamp = await context.UserTokens.AsNoTracking()
            .Where(row => row.UserId == userId && row.LoginProvider == StampProvider && row.Name == current.FamilyId.ToString("N"))
            .Select(row => row.Value).SingleOrDefaultAsync(cancellationToken);

        var reason = current.UsedAt is not null ? "replay"
            : !CanAuthenticate(user) || string.IsNullOrEmpty(stamp) || !string.Equals(stamp, user!.SecurityStamp, StringComparison.Ordinal) ? "account_invalid"
            : current.ExpiresAt <= DateTime.UtcNow ? "expired"
            : current.RevokedAt is not null ? "revoked" : null;
        if (reason is not null)
        {
            await RevokeFamilyAsync(current.UserId, current.FamilyId, reason, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return SessionResult.InvalidSession();
        }

        var rawToken = NewToken();
        var replacement = NewRefresh(current.UserId, current.FamilyId, rawToken, current.ExpiresAt);
        context.RefreshTokens.Add(replacement);
        // Insert the child first to satisfy the self-referencing FK, still inside this transaction.
        await context.SaveChangesAsync(cancellationToken);
        current.UsedAt = DateTime.UtcNow;
        current.RevokedAt = current.UsedAt;
        current.RevokedReason = "rotated";
        current.ReplacedById = replacement.Id;
        current.Version = Guid.NewGuid();
        await context.SaveChangesAsync(cancellationToken);
        var response = await issuer.CreateAsync(user!, current.FamilyId);
        await transaction.CommitAsync(cancellationToken);
        return SessionResult.Success(response, rawToken, replacement.ExpiresAt);
    }

    public async Task LogoutAsync(string? token, CancellationToken cancellationToken = default)
    {
        var hash = HashIfValid(token);
        if (hash is null) return;
        var row = await context.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(row => row.TokenHash == hash, cancellationToken);
        if (row is null) return;

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await LockUserAsync(row.UserId, cancellationToken);
        await RevokeFamilyAsync(row.UserId, row.FamilyId, "logout", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<ApplicationUser?> LockUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        // All session mutations lock the user first; a waiting request re-reads the token after acquiring it.
        return await context.Users.FromSqlInterpolated($"SELECT * FROM users WHERE id = {userId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
    }

    private async Task RevokeFamilyAsync(Guid userId, Guid familyId, string reason, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var version = Guid.NewGuid();
        await context.RefreshTokens.Where(row => row.UserId == userId && row.FamilyId == familyId && row.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.RevokedAt, now)
                .SetProperty(row => row.RevokedReason, reason).SetProperty(row => row.Version, version), cancellationToken);
        var name = familyId.ToString("N");
        await context.UserTokens.Where(row => row.UserId == userId && row.LoginProvider == StampProvider && row.Name == name)
            .ExecuteDeleteAsync(cancellationToken);
    }

    internal static bool CanAuthenticate(ApplicationUser? user) => user is { IsActive: true }
        && (!user.LockoutEnabled || user.LockoutEnd is null || user.LockoutEnd <= DateTimeOffset.UtcNow);

    private static string NewToken() => Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));

    private static string? HashIfValid(string? token) => token is { Length: 43 }
        && token.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_')
        ? Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))) : null;

    private static RefreshToken NewRefresh(Guid userId, Guid familyId, string token, DateTime expiresAt) => new()
    {
        UserId = userId, FamilyId = familyId, TokenHash = HashIfValid(token)!, ExpiresAt = expiresAt
    };

    private static void EnsureSuccess(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException("Identity session update failed.");
    }
}
