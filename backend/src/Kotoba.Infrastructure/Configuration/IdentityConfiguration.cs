using Kotoba.Application.Authentication.Shared;
using Kotoba.Infrastructure.Identity;
using Kotoba.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Kotoba.Application.Authentication.Interfaces;
using Kotoba.Infrastructure.Authentication.Register;

namespace Kotoba.Infrastructure.Configuration;

public static class IdentityConfiguration
{
    public static IServiceCollection AddKotobaIdentity(this IServiceCollection services)
    {
        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);

                options.Password.RequiredLength = AuthInputLimits.PasswordMinLength;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredUniqueChars = 1;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddUserStore<KotobaUserStore>()
            .AddRoleStore<RoleStore<IdentityRole<Guid>, KotobaDbContext, Guid>>()
            .AddClaimsPrincipalFactory<KotobaClaimsPrincipalFactory>();

        services.AddScoped<RoleSessionInvalidator>();
        services.AddScoped<IdentitySeeder>();
        services.AddScoped<IUserRegistration, UserRegistration>();
        services.AddScoped<Kotoba.Application.Accounts.Admin.IAccountAdministration, AccountAdministration>();

        return services;
    }
}
