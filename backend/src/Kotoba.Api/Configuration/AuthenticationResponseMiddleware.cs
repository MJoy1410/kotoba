namespace Kotoba.Api.Configuration;

public static class AuthenticationResponseMiddleware
{
    public static IApplicationBuilder UseKotobaAuthResponseHeaders(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        if (context.Request.Path.StartsWithSegments("/api/auth"))
        {
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.Pragma = "no-cache";
        }
        await next(context);
    });
}
