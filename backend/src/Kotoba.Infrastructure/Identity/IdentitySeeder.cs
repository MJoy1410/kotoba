using System.Security.Claims;
using Kotoba.Application.Authorization;
using Kotoba.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;

namespace Kotoba.Infrastructure.Identity;

public class IdentitySeeder
{
    private static readonly string[] SeedRoleNames =
    [
        RoleNames.Learner,
        RoleNames.Moderator,
        RoleNames.Admin
    ];

    private readonly RoleManager<IdentityRole<Guid>> _roleManager;
    private readonly KotobaDbContext _context;
    private readonly RoleSessionInvalidator _sessionInvalidator;

    public IdentitySeeder(RoleManager<IdentityRole<Guid>> roleManager, KotobaDbContext context, RoleSessionInvalidator sessionInvalidator)
    {
        _roleManager = roleManager;
        _context = context;
        _sessionInvalidator = sessionInvalidator;
    }

    public async Task SeedAsync()
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        await SeedRolesAsync();
        await SeedPermissionsAsync();

        await transaction.CommitAsync();
    }

    private async Task SeedRolesAsync()
    {
        foreach (var roleName in SeedRoleNames)
        {
            if (await _roleManager.RoleExistsAsync(roleName))
            {
                continue;
            }

            var role = new IdentityRole<Guid>(roleName)
            {
                Id = Guid.NewGuid()
            };

            var result = await _roleManager.CreateAsync(role);

            EnsureSucceeded(result, $"create role '{roleName}'");
        }
    }

    private async Task SeedPermissionsAsync()
    {
        foreach (var roleName in SeedRoleNames)
        {
            var role = await _roleManager.FindByNameAsync(roleName)
                ?? throw new InvalidOperationException($"Role '{roleName}' is missing.");

            var expectedPermissions = RolePermissions.GetForRole(roleName)
                .ToHashSet(StringComparer.Ordinal);

            var roleClaims = await _roleManager.GetClaimsAsync(role);

            var existingPermissions = roleClaims
                .Where(x => x.Type == Permissions.ClaimType)
                .Select(x => x.Value)
                .ToHashSet(StringComparer.Ordinal);

            var claimsToRemove = roleClaims
                .Where(x => x.Type == Permissions.ClaimType
                    && !expectedPermissions.Contains(x.Value))
                .ToArray();

            var permissionsToAdd = expectedPermissions
                .Where(x => !existingPermissions.Contains(x))
                .ToArray();

            if (claimsToRemove.Length == 0 && permissionsToAdd.Length == 0)
            {
                continue;
            }

            foreach (var claim in claimsToRemove)
            {
                var result = await _roleManager.RemoveClaimAsync(role, claim);

                EnsureSucceeded(result, $"remove permission from '{roleName}'");
            }

            foreach (var permission in permissionsToAdd)
            {
                var claim = new Claim(Permissions.ClaimType, permission);
                var result = await _roleManager.AddClaimAsync(role, claim);

                EnsureSucceeded(result, $"add permission to '{roleName}'");
            }

            await _sessionInvalidator.InvalidateAsync(roleName);
        }
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (result.Succeeded)
        {
            return;
        }

        var errorCodes = string.Join("; ", result.Errors.Select(x => x.Code));

        throw new InvalidOperationException(
            $"Could not {operation}: {errorCodes}");
    }
}