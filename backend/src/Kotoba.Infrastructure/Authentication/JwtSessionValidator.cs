using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Kotoba.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kotoba.Infrastructure.Authentication;

public sealed class JwtSessionValidator
{
    private readonly KotobaDbContext _context;

    public JwtSessionValidator(KotobaDbContext context)
    {
        _context = context;
    }

    public async Task<bool> ValidateAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        if (principal.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        var subject = GetSingleClaimValue(principal, JwtRegisteredClaimNames.Sub);
        var session = GetSingleClaimValue(principal, JwtClaimNames.SessionId);
        var stamp = GetSingleClaimValue(principal, JwtClaimNames.SecurityStamp);

        if (!Guid.TryParse(subject, out var userId) || userId == Guid.Empty)
        {
            return false;
        }

        if (!Guid.TryParse(session, out var familyId) || familyId == Guid.Empty)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(stamp))
        {
            return false;
        }

        var user = await _context.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == userId, cancellationToken);

        if (user is null || !user.IsActive)
        {
            return false;
        }

        var now = DateTimeOffset.UtcNow;

        if (user.LockoutEnabled && user.LockoutEnd is { } lockoutEnd && lockoutEnd > now)
        {
            return false;
        }

        if (!string.Equals(user.SecurityStamp, stamp, StringComparison.Ordinal))
        {
            return false;
        }

        var nowUtc = now.UtcDateTime;

        return await _context.RefreshTokens
            .AsNoTracking()
            .AnyAsync(
                x => x.UserId == userId
                    && x.FamilyId == familyId
                    && x.UsedAt == null
                    && x.RevokedAt == null
                    && x.ExpiresAt > nowUtc,
                cancellationToken);
    }

    private static string? GetSingleClaimValue(ClaimsPrincipal principal, string claimType)
    {
        var claims = principal.FindAll(claimType).ToArray();

        return claims.Length == 1 ? claims[0].Value : null;
    }
}