using System.Security.Claims;
using Kotoba.Application.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Kotoba.Infrastructure.Identity;

public class KotobaClaimsPrincipalFactory : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole<Guid>>
{
    public KotobaClaimsPrincipalFactory(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole<Guid>> roleManager, IOptions<IdentityOptions> options) : base(userManager, roleManager, options)
    {
    }

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var userId = await UserManager.GetUserIdAsync(user);
        var userName = await UserManager.GetUserNameAsync(user)
            ?? throw new InvalidOperationException("User name is missing.");

        var identity = new ClaimsIdentity(
            IdentityConstants.ApplicationScheme,
            Options.ClaimsIdentity.UserNameClaimType,
            Options.ClaimsIdentity.RoleClaimType);

        identity.AddClaim(new Claim(Options.ClaimsIdentity.UserIdClaimType, userId));
        identity.AddClaim(new Claim(Options.ClaimsIdentity.UserNameClaimType, userName));

        var email = await UserManager.GetEmailAsync(user);

        if (!string.IsNullOrEmpty(email))
        {
            identity.AddClaim(new Claim(Options.ClaimsIdentity.EmailClaimType, email));
        }

        var securityStamp = await UserManager.GetSecurityStampAsync(user);

        identity.AddClaim(new Claim(
            Options.ClaimsIdentity.SecurityStampClaimType,
            securityStamp));

        var roleNames = await UserManager.GetRolesAsync(user);
        var permissions = new HashSet<string>(StringComparer.Ordinal);

        foreach (var roleName in roleNames.Distinct(StringComparer.Ordinal))
        {
            var role = await RoleManager.FindByNameAsync(roleName)
                ?? throw new InvalidOperationException("User role no longer exists. Try signing in again.");

            identity.AddClaim(new Claim(Options.ClaimsIdentity.RoleClaimType, roleName));

            var roleClaims = await RoleManager.GetClaimsAsync(role);

            foreach (var claim in roleClaims)
            {
                if (claim.Type == Permissions.ClaimType && Permissions.IsKnown(claim.Value))
                {
                    permissions.Add(claim.Value);
                }
            }
        }

        foreach (var permission in permissions)
        {
            identity.AddClaim(new Claim(Permissions.ClaimType, permission));
        }

        return identity;
    }
}