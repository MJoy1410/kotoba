using System.Security.Claims;
using Kotoba.Api.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.Extensions.Options;

namespace Kotoba.Api.Configuration;

public static class GoogleAuthenticationConfiguration
{
    public const string ExternalScheme = "Kotoba.External";
    public const string VerifiedEmailClaim = "kotoba.google.email_verified";

    public static IServiceCollection AddKotobaGoogleAuthentication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<GoogleFlowStore>();
        // Always register the isolated cookie so completion can safely reject a missing/disabled Google flow.
        var authentication = services.AddAuthentication().AddCookie(ExternalScheme, options =>
        {
            options.Cookie.Name = "__Host-kotoba-external";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.Path = "/";
            options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
            options.SlidingExpiration = false;
            options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = 401; return Task.CompletedTask; };
            options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; };
        });

        authentication.AddGoogle(options =>
        {
            options.SignInScheme = ExternalScheme;
            options.CallbackPath = "/signin-google";
            options.UsePkce = true;
            options.SaveTokens = false;
            options.RemoteAuthenticationTimeout = TimeSpan.FromMinutes(5);
            options.BackchannelTimeout = TimeSpan.FromSeconds(15);
            options.Events.OnRedirectToAuthorizationEndpoint = context => context.Response.WriteAsJsonAsync(new { authorizationUrl = context.RedirectUri });
            options.Events.OnCreatingTicket = context =>
            {
                // The default endpoint is userinfo v3. v2 is supported only as a legacy response shape.
                // An explicit false/non-boolean v3 value must never fall back to a true v2 value.
                var verified = context.User.TryGetProperty("email_verified", out var value)
                    ? value.ValueKind == System.Text.Json.JsonValueKind.True
                    : context.User.TryGetProperty("verified_email", out value) && value.ValueKind == System.Text.Json.JsonValueKind.True;
                context.Identity!.AddClaim(new Claim(VerifiedEmailClaim, verified ? "true" : "false"));
                return Task.CompletedTask;
            };
            options.Events.OnRemoteFailure = async context =>
            {
                context.HandleResponse();
                context.HttpContext.RequestServices.GetRequiredService<GoogleFlowStore>().Consume(context.Properties?.GetFlowValue("flow"));
                await context.HttpContext.SignOutAsync(ExternalScheme);
                context.Response.Redirect(ResultUrl(context.HttpContext, "oauth_failed"));
            };
        });
        // Resolve configuration through DI so tests and environment overrides apply before options are built.
        services.AddOptions<GoogleOptions>(GoogleDefaults.AuthenticationScheme).Configure<IConfiguration>((options, config) =>
        {
            var clientId = config["Authentication:Google:ClientId"];
            var clientSecret = config["Authentication:Google:ClientSecret"];
            if (string.IsNullOrWhiteSpace(clientId) != string.IsNullOrWhiteSpace(clientSecret))
                throw new InvalidOperationException("Google authentication requires both ClientId and ClientSecret.");
            // The start endpoint rejects disabled Google before challenging this handler.
            options.ClientId = string.IsNullOrWhiteSpace(clientId) ? "disabled" : clientId;
            options.ClientSecret = string.IsNullOrWhiteSpace(clientSecret) ? "disabled" : clientSecret;
        }).ValidateOnStart();
        return services;
    }

    public static string ResultUrl(HttpContext context, string status) =>
        context.RequestServices.GetRequiredService<IOptions<WebOptions>>().Value.AllowedOrigins[0] + "/auth/callback?status=" + status;

    public static string? GetFlowValue(this AuthenticationProperties properties, string key) =>
        properties.Items.TryGetValue(key, out var value) ? value : null;
}
