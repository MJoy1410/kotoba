using System.Data;
using Kotoba.Application.Accounts.Admin;
using Kotoba.Application.Authorization;
using Kotoba.Infrastructure.Authentication;
using Kotoba.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Kotoba.Infrastructure.Identity;

public sealed class AccountAdministration(KotobaDbContext db, UserManager<ApplicationUser> users) : IAccountAdministration
{
    private static readonly string[] KnownRoles = [RoleNames.Learner, RoleNames.Moderator, RoleNames.Admin];

    public async Task<AccountPage> ListAsync(int page, int pageSize, string query, CancellationToken cancellationToken)
    {
        // One snapshot for count/page/role joins, with deterministic pagination.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var source = db.Users.AsNoTracking();
        if (query.Length > 0)
        {
            var lowered = query.ToLowerInvariant();
            source = source.Where(user => user.Email!.ToLower().Contains(lowered) || user.DisplayName.ToLower().Contains(lowered));
        }
        var count = await source.CountAsync(cancellationToken);
        var rows = await source.OrderByDescending(user => user.CreatedAt).ThenBy(user => user.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(cancellationToken);
        var ids = rows.Select(user => user.Id).ToArray();
        var memberships = await (from member in db.UserRoles.AsNoTracking()
                                 join role in db.Roles.AsNoTracking() on member.RoleId equals role.Id
                                 where ids.Contains(member.UserId)
                                 select new { member.UserId, role.Name }).ToArrayAsync(cancellationToken);
        var result = rows.Select(user => ToAccount(user, memberships.Where(member => member.UserId == user.Id)
            .Select(member => member.Name!).Order(StringComparer.Ordinal).ToArray())).ToArray();
        await transaction.CommitAsync(cancellationToken);
        return new(result, page, pageSize, count);
    }

    public Task<AccountChangeResult> ChangeRolesAsync(AccountActor actor, Guid id, ChangeRolesRequest request, CancellationToken cancellationToken)
    {
        if (request.Roles is not { Length: >= 1 and <= 3 } roles || roles.Any(role => !KnownRoles.Contains(role, StringComparer.Ordinal))
            || roles.Distinct(StringComparer.Ordinal).Count() != roles.Length || !ValidVersion(request.Version))
            return Task.FromResult(new AccountChangeResult(AccountChangeStatus.ValidationFailed));
        return ChangeAsync(actor, id, request.Version!, roles, null, Permissions.RolesManage, cancellationToken);
    }

    public Task<AccountChangeResult> ChangeStatusAsync(AccountActor actor, Guid id, ChangeAccountStatusRequest request, CancellationToken cancellationToken)
    {
        if (request.IsActive is null || !ValidVersion(request.Version))
            return Task.FromResult(new AccountChangeResult(AccountChangeStatus.ValidationFailed));
        return ChangeAsync(actor, id, request.Version!, null, request.IsActive, Permissions.UsersManage, cancellationToken);
    }

    private async Task<AccountChangeResult> ChangeAsync(AccountActor actor, Guid id, string version, string[]? roles, bool? active, string permission, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // Every account-administration mutation takes this transaction lock before user locks.
        // Prevents two admins each observing the other as the remaining admin (write skew).
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(126349009, 8)", cancellationToken);
        foreach (var userId in new[] { actor.Id, id }.Distinct().Order())
            _ = await db.Users.FromSqlInterpolated($"SELECT * FROM users WHERE id = {userId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken);
        var currentActor = await db.Users.SingleOrDefaultAsync(user => user.Id == actor.Id, cancellationToken);
        if (!AuthenticationSessions.CanAuthenticate(currentActor) || currentActor!.SecurityStamp != actor.Stamp)
            return new(AccountChangeStatus.InvalidSession);
        if (!await db.RefreshTokens.AnyAsync(token => token.UserId == actor.Id && token.FamilyId == actor.FamilyId
            && token.UsedAt == null && token.RevokedAt == null && token.ExpiresAt > DateTime.UtcNow, cancellationToken))
            return new(AccountChangeStatus.InvalidSession);
        var authorized = await (from membership in db.UserRoles
                                join role in db.Roles on membership.RoleId equals role.Id
                                join claim in db.RoleClaims on role.Id equals claim.RoleId
                                where membership.UserId == actor.Id && role.Name == RoleNames.Admin
                                    && claim.ClaimType == Permissions.ClaimType && claim.ClaimValue == permission
                                select membership.UserId).AnyAsync(cancellationToken);
        if (!authorized) return new(AccountChangeStatus.Forbidden);
        var target = await db.Users.SingleOrDefaultAsync(user => user.Id == id, cancellationToken);
        if (target is null) return new(AccountChangeStatus.NotFound);
        if (target.ConcurrencyStamp != version) return new(AccountChangeStatus.Changed);
        var before = (await users.GetRolesAsync(target)).Order(StringComparer.Ordinal).ToArray();
        var after = (roles ?? before).Order(StringComparer.Ordinal).ToArray();
        var nextActive = active ?? target.IsActive;
        var wasAvailableAdmin = AuthenticationSessions.CanAuthenticate(target) && before.Contains(RoleNames.Admin);
        var remainsAvailableAdmin = nextActive && after.Contains(RoleNames.Admin)
            && (active == true || !target.LockoutEnabled || target.LockoutEnd is null || target.LockoutEnd <= DateTimeOffset.UtcNow);
        if (wasAvailableAdmin && !remainsAvailableAdmin)
        {
            var now = DateTimeOffset.UtcNow;
            var hasOther = await (from user in db.Users
                                  join membership in db.UserRoles on user.Id equals membership.UserId
                                  join role in db.Roles on membership.RoleId equals role.Id
                                  where user.Id != id && user.IsActive && (!user.LockoutEnabled || user.LockoutEnd == null || user.LockoutEnd <= now)
                                      && role.Name == RoleNames.Admin
                                  select user.Id).AnyAsync(cancellationToken);
            if (!hasOther) return new(AccountChangeStatus.LastAdmin);
        }
        var resetsLockout = active == true && (target.LockoutEnd is not null || target.AccessFailedCount != 0);
        if (before.SequenceEqual(after) && nextActive == target.IsActive && !resetsLockout)
            return new(AccountChangeStatus.Succeeded, ToAccount(target, before));
        Ensure(await users.RemoveFromRolesAsync(target, before.Except(after)));
        Ensure(await users.AddToRolesAsync(target, after.Except(before)));
        target.IsActive = nextActive;
        if (active == true) { target.LockoutEnd = null; target.AccessFailedCount = 0; }
        target.UpdatedAt = DateTime.UtcNow;
        Ensure(await users.UpdateSecurityStampAsync(target));
        var changedAt = target.UpdatedAt;
        var newVersion = Guid.NewGuid();
        await db.RefreshTokens.Where(token => token.UserId == id && token.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.RevokedAt, changedAt)
                .SetProperty(token => token.RevokedReason, roles is null ? "account_status_changed" : "user_roles_changed")
                .SetProperty(token => token.Version, newVersion), cancellationToken);
        await db.UserTokens.Where(token => token.UserId == id && token.LoginProvider == "Kotoba.SessionStamp").ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(AccountChangeStatus.Succeeded, ToAccount(target, after));
    }

    private static bool ValidVersion(string? version) => version is { Length: > 0 and <= 100 } && !string.IsNullOrWhiteSpace(version);
    private static ManagedAccount ToAccount(ApplicationUser user, string[] roles) => new(user.Id, user.Email!, user.DisplayName, roles,
        user.IsActive, user.LockoutEnd, user.CreatedAt, user.UpdatedAt, user.ConcurrencyStamp!);
    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException("Account administration update failed.");
    }
}
