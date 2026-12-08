using Kotoba.Infrastructure.Authentication;
using Microsoft.Extensions.DependencyInjection;

namespace Kotoba.Infrastructure.Configuration;

public static class TokenConfiguration
{
    public static IServiceCollection AddKotobaTokenServices(this IServiceCollection services)
    {
        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.Issuer),
                "Jwt:Issuer is required.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.Audience),
                "Jwt:Audience is required.")
            .Validate(
                options => options.AccessTokenMinutes is >= 1 and <= 60,
                "Jwt:AccessTokenMinutes must be between 1 and 60.")
            .Validate(
                options => options.HasValidSigningKey(),
                "Jwt:SigningKeyBase64 must contain a valid Base64 key of at least 32 bytes.")
            .ValidateOnStart();

        services.AddScoped<JwtTokenIssuer>();
        services.AddScoped<JwtSessionValidator>();
        services.AddOptions<RefreshSessionOptions>()
            .BindConfiguration(RefreshSessionOptions.SectionName)
            .Validate(options => options.LifetimeDays is >= 1 and <= 30, "RefreshSession:LifetimeDays must be between 1 and 30.")
            .ValidateOnStart();
        services.AddScoped<AuthenticationSessions>();
        services.AddScoped<Kotoba.Application.Authentication.Interfaces.IAuthenticationSessions>(provider => provider.GetRequiredService<AuthenticationSessions>());
        services.AddScoped<Kotoba.Application.Authentication.Interfaces.IGoogleAuthentication, GoogleAuthentication>();

        return services;
    }
}
