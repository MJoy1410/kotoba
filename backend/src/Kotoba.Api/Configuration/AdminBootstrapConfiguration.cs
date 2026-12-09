using Kotoba.Infrastructure.Identity;
using Kotoba.Infrastructure.Persistence;
using Kotoba.Application.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Kotoba.Api.Configuration;

public static class AdminBootstrapConfiguration
{
    // Explicit local maintenance command; never an HTTP endpoint or automatic startup promotion.
    public static async Task<bool> BootstrapAdminIfRequestedAsync(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>("BootstrapAdmin")) return false;
        if (!app.Environment.IsDevelopment()) throw new InvalidOperationException("Admin bootstrap is Development only.");
        var email = app.Configuration["AdminBootstrap:Email"]?.Trim();
        if (string.IsNullOrEmpty(email)) throw new InvalidOperationException("AdminBootstrap:Email must identify an existing account.");
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<KotobaDbContext>();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(126349009, 8)");
        if (await (from member in db.UserRoles join role in db.Roles on member.RoleId equals role.Id
                   where role.Name == RoleNames.Admin select member).AnyAsync())
            throw new InvalidOperationException("An Admin already exists. Use account administration instead.");
        var normalized = manager.NormalizeEmail(email);
        var user = await db.Users.FromSqlInterpolated($"SELECT * FROM users WHERE normalized_email = {normalized} FOR UPDATE").SingleOrDefaultAsync()
            ?? throw new InvalidOperationException("Existing account was not found. Register or sign in with Google first.");
        if (!user.IsActive || (user.LockoutEnabled && user.LockoutEnd > DateTimeOffset.UtcNow))
            throw new InvalidOperationException("Bootstrap account must be active and not temporarily locked.");
        if (!(await manager.AddToRoleAsync(user, RoleNames.Admin)).Succeeded) throw new InvalidOperationException("Could not assign bootstrap role.");
        user.UpdatedAt = DateTime.UtcNow;
        if (!(await manager.UpdateSecurityStampAsync(user)).Succeeded) throw new InvalidOperationException("Could not invalidate old sessions.");
        await db.RefreshTokens.Where(token => token.UserId == user.Id && token.RevokedAt == null).ExecuteUpdateAsync(setters => setters
            .SetProperty(token => token.RevokedAt, user.UpdatedAt).SetProperty(token => token.RevokedReason, "admin_bootstrap").SetProperty(token => token.Version, Guid.NewGuid()));
        await db.UserTokens.Where(token => token.UserId == user.Id && token.LoginProvider == "Kotoba.SessionStamp").ExecuteDeleteAsync();
        await transaction.CommitAsync();
        app.Logger.LogInformation("Initial Admin configured. Sign in again to use account administration.");
        return true;
    }
}
