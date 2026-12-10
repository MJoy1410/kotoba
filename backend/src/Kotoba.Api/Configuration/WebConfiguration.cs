using Microsoft.Extensions.Options;

namespace Kotoba.Api.Configuration;

public sealed class WebOptions
{
    public string[] AllowedOrigins { get; set; } = [];

    public bool IsValid() => AllowedOrigins.Length > 0 && AllowedOrigins.All(origin =>
        !origin.Contains('*') && Uri.TryCreate(origin, UriKind.Absolute, out var uri) && uri.Scheme == "https"
        && uri.GetLeftPart(UriPartial.Authority) == origin && string.IsNullOrEmpty(uri.UserInfo));
}

public static class WebConfiguration
{
    public const string CorsPolicy = "Kotoba.Web";

    public static IServiceCollection AddKotobaWeb(this IServiceCollection services)
    {
        services.AddOptions<WebOptions>().BindConfiguration("Web")
            .Validate(options => options.IsValid(), "Web:AllowedOrigins must contain exact HTTPS origins without paths or wildcards.")
            .ValidateOnStart();
        services.AddCors();
        services.AddOptions<Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions>()
            .Configure<IOptions<WebOptions>>((cors, web) => cors.AddPolicy(CorsPolicy, policy =>
                policy.WithOrigins(web.Value.AllowedOrigins).WithMethods("GET", "HEAD", "POST", "PUT")
                    .WithHeaders("Content-Type", "Authorization", "Range").WithExposedHeaders("Content-Range", "Accept-Ranges", "Content-Length", "Content-Disposition").AllowCredentials()));
        return services;
    }
}
