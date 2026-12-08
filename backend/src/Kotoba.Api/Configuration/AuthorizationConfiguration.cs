using Kotoba.Application.Authorization;

namespace Kotoba.Api.Configuration;

public static class AuthorizationConfiguration
{
    public static IServiceCollection AddKotobaAuthorization(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            foreach (var permission in Permissions.All)
            {
                options.AddPolicy(permission, policy =>
                {
                    policy.RequireAuthenticatedUser();
                    policy.RequireClaim(Permissions.ClaimType, permission);
                });
            }
        });

        return services;
    }
}
