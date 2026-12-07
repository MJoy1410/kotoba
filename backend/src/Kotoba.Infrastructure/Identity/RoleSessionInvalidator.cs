using Kotoba.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Kotoba.Infrastructure.Identity;

public class RoleSessionInvalidator
{
    private readonly KotobaDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public RoleSessionInvalidator(KotobaDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task InvalidateAsync(string roleName)
    {
        if (_context.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Role session invalidation requires an active transaction.");
        }

        var users = await _userManager.GetUsersInRoleAsync(roleName);

        if (users.Count == 0)
        {
            return;
        }

        var now = DateTime.UtcNow;

        foreach (var user in users)
        {
            user.UpdatedAt = now;

            var result = await _userManager.UpdateSecurityStampAsync(user);

            if (!result.Succeeded)
            {
                var errorCodes = string.Join("; ", result.Errors.Select(x => x.Code));

                throw new InvalidOperationException(
                    $"Could not invalidate user sessions: {errorCodes}");
            }
        }

        var userIds = users.Select(x => x.Id).ToArray();

        var refreshTokens = await _context.RefreshTokens
            .Where(x => userIds.Contains(x.UserId) && x.RevokedAt == null)
            .ToListAsync();

        foreach (var token in refreshTokens)
        {
            token.RevokedAt = now;
            token.RevokedReason = "role_permissions_changed";
            token.Version = Guid.NewGuid();
        }

        await _context.SaveChangesAsync();
    }
}