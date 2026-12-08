using System.ComponentModel.DataAnnotations;
using Kotoba.Application.Authentication.Google;
using Kotoba.Application.Authentication.Interfaces;
using Kotoba.Application.Authentication.Shared;
using Kotoba.Application.Authorization;
using Kotoba.Infrastructure.Identity;
using Kotoba.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Kotoba.Infrastructure.Authentication;

public sealed class GoogleAuthentication(KotobaDbContext context, UserManager<ApplicationUser> users, AuthenticationSessions sessions) : IGoogleAuthentication
{
    private const string Provider = "Google";

    public async Task<bool> VerifyLinkAsync(GoogleLinkContext account, string password, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length > AuthInputLimits.PasswordMaxLength) return false;
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var user = await LockUserAsync(account.UserId, cancellationToken);
        if (!await ValidAccountAsync(user, account, cancellationToken)) return false;
        if (!await users.CheckPasswordAsync(user!, password))
        {
            if (user!.LockoutEnabled) Ensure(await users.AccessFailedAsync(user));
            await transaction.CommitAsync(cancellationToken);
            return false;
        }
        Ensure(await users.ResetAccessFailedCountAsync(user!));
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<GoogleLoginResult> CompleteAsync(GoogleIdentity identity, GoogleLinkContext? account = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(identity.Subject) || identity.Subject.Length > 128 || !identity.EmailVerified
            || string.IsNullOrWhiteSpace(identity.Email) || identity.Email.Length > 256 || !new EmailAddressAttribute().IsValid(identity.Email))
            return new(GoogleLoginStatus.InvalidExternal);

        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            // Serialize callbacks for the same provider identity, including first-time registration.
            var lockKey = $"Kotoba.Google:{identity.Subject}";
            await context.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))", cancellationToken);
            var login = await context.UserLogins.AsNoTracking()
                .SingleOrDefaultAsync(row => row.LoginProvider == Provider && row.ProviderKey == identity.Subject, cancellationToken);
            ApplicationUser? user;
            if (account is not null)
            {
                user = await LockUserAsync(account.UserId, cancellationToken);
                if (!await ValidAccountAsync(user, account, cancellationToken)) return new(GoogleLoginStatus.InvalidAccount);
                if (login is not null && login.UserId != account.UserId) return new(GoogleLoginStatus.LinkConflict);
                if (await context.UserLogins.AnyAsync(row => row.UserId == account.UserId && row.LoginProvider == Provider
                    && row.ProviderKey != identity.Subject, cancellationToken)) return new(GoogleLoginStatus.LinkConflict);
                if (login is null) Ensure(await users.AddLoginAsync(user!, new UserLoginInfo(Provider, identity.Subject, Provider)));

                Ensure(await users.UpdateSecurityStampAsync(user!));
                var now = DateTime.UtcNow;
                var version = Guid.NewGuid();
                await context.RefreshTokens.Where(row => row.UserId == account.UserId && row.RevokedAt == null)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.RevokedAt, now)
                        .SetProperty(row => row.RevokedReason, "google_linked").SetProperty(row => row.Version, version), cancellationToken);
                await context.UserTokens.Where(row => row.UserId == account.UserId && row.LoginProvider == "Kotoba.SessionStamp")
                    .ExecuteDeleteAsync(cancellationToken);
            }
            else if (login is not null)
            {
                user = await LockUserAsync(login.UserId, cancellationToken);
                if (!AuthenticationSessions.CanAuthenticate(user)) return new(GoogleLoginStatus.InvalidAccount);
                // Provider key is authoritative. A changed Google email never moves a link to another local account.
            }
            else
            {
                if (await users.FindByEmailAsync(identity.Email) is not null) return new(GoogleLoginStatus.AccountLinkRequired);
                var name = identity.DisplayName.Trim();
                user = new ApplicationUser { Email = identity.Email, EmailConfirmed = true, DisplayName = name.Length == 0 ? "Google learner" : name[..Math.Min(name.Length, 100)] };
                user.UserName = user.Id.ToString("N");
                var created = await users.CreateAsync(user);
                if (created.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.DuplicateEmail))) return new(GoogleLoginStatus.AccountLinkRequired);
                Ensure(created);
                Ensure(await users.AddToRoleAsync(user, RoleNames.Learner));
                Ensure(await users.AddLoginAsync(user, new UserLoginInfo(Provider, identity.Subject, Provider)));
            }

            var session = await sessions.CreateForUserAsync(user!, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new(account is null ? GoogleLoginStatus.SignedIn : GoogleLoginStatus.Linked, session);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, TableName: "users", ConstraintName: "ux_users_normalized_email" })
        {
            context.ChangeTracker.Clear();
            return new(GoogleLoginStatus.AccountLinkRequired);
        }
    }

    private Task<ApplicationUser?> LockUserAsync(Guid id, CancellationToken cancellationToken) =>
        context.Users.FromSqlInterpolated($"SELECT * FROM users WHERE id = {id} FOR UPDATE").SingleOrDefaultAsync(cancellationToken);

    private async Task<bool> ValidAccountAsync(ApplicationUser? user, GoogleLinkContext account, CancellationToken cancellationToken)
    {
        if (!AuthenticationSessions.CanAuthenticate(user) || string.IsNullOrEmpty(account.SecurityStamp)
            || !string.Equals(user!.SecurityStamp, account.SecurityStamp, StringComparison.Ordinal)) return false;
        var family = account.FamilyId.ToString("N");
        return await context.UserTokens.AnyAsync(row => row.UserId == account.UserId && row.LoginProvider == "Kotoba.SessionStamp"
                && row.Name == family && row.Value == account.SecurityStamp, cancellationToken)
            && await context.RefreshTokens.AnyAsync(row => row.UserId == account.UserId && row.FamilyId == account.FamilyId
                && row.RevokedAt == null && row.UsedAt == null && row.ExpiresAt > DateTime.UtcNow, cancellationToken);
    }

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException("Google account update failed.");
    }
}
