namespace Kotoba.Api.Configuration;

public static class AuthenticationResponseMiddleware
{
    public static IApplicationBuilder UseKotobaAuthResponseHeaders(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        if (context.Request.Path.StartsWithSegments("/api/auth") || context.Request.Path.StartsWithSegments("/api/admin") || context.Request.Path == "/signin-google")
        {
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.Pragma = "no-cache";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
        }
        await next(context);
    });
}
