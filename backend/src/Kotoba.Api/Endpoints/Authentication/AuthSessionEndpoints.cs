using System.Diagnostics;
using Kotoba.Application.Authentication.Interfaces;
using Kotoba.Application.Authentication.Login;
using Kotoba.Application.Authentication.Shared;

namespace Kotoba.Api.Endpoints.Authentication;

public static class AuthSessionEndpoints
{
    public const string RefreshCookieName = "__Host-kotoba-refresh";

    public static void MapSessionEndpoints(this RouteGroupBuilder group)
    {
        group.MapPost("/login", LoginAsync).AllowAnonymous().AddEndpointFilter<SessionRequestFilter>();
        group.MapPost("/refresh", RefreshAsync).AllowAnonymous().AddEndpointFilter<SessionRequestFilter>();
        group.MapPost("/logout", LogoutAsync).AllowAnonymous().AddEndpointFilter<SessionRequestFilter>();
    }

    private static async Task<IResult> LoginAsync(LoginRequest request, LoginUseCase useCase, HttpContext context, CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(request, cancellationToken);
        return ToHttpResult(result, context);
    }

    private static async Task<IResult> RefreshAsync(IAuthenticationSessions sessions, HttpContext context, CancellationToken cancellationToken)
    {
        var result = await sessions.RefreshAsync(context.Request.Cookies[RefreshCookieName], cancellationToken);
        if (result.Status != SessionStatus.Succeeded) DeleteCookie(context);
        return ToHttpResult(result, context);
    }

    private static async Task<IResult> LogoutAsync(IAuthenticationSessions sessions, HttpContext context, CancellationToken cancellationToken)
    {
        await sessions.LogoutAsync(context.Request.Cookies[RefreshCookieName], cancellationToken);
        DeleteCookie(context);
        return TypedResults.NoContent();
    }

    private static IResult ToHttpResult(SessionResult result, HttpContext context)
    {
        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
        if (result.Status == SessionStatus.Succeeded)
        {
            if (result.Response is null || result.RefreshToken is null)
                throw new InvalidOperationException("Session succeeded without tokens.");
            AppendCookie(context, result);
            return TypedResults.Ok(result.Response);
        }
        if (result.Status == SessionStatus.ValidationFailed)
            return TypedResults.ValidationProblem(result.Errors.ToDictionary(pair => pair.Key, pair => pair.Value),
                title: "Request validation failed.", extensions: new Dictionary<string, object?> { ["code"] = "validation_failed", ["traceId"] = traceId });

        context.Response.Headers.WWWAuthenticate = "Bearer";
        return TypedResults.Problem(statusCode: 401, title: "Authentication failed.",
            extensions: new Dictionary<string, object?>
            {
                ["code"] = result.Status == SessionStatus.InvalidCredentials ? "auth.invalid_credentials" : "auth.invalid_session",
                ["traceId"] = traceId
            });
    }

    private static CookieOptions CookieOptions(DateTime? expiresAt = null) => new()
    {
        HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/",
        Expires = expiresAt is { } value ? new DateTimeOffset(value) : null
    };

    internal static void AppendCookie(HttpContext context, SessionResult result)
    {
        if (result.Status != SessionStatus.Succeeded || result.RefreshToken is null)
            throw new InvalidOperationException("Cannot set cookie without a successful session.");
        context.Response.Cookies.Append(RefreshCookieName, result.RefreshToken, CookieOptions(result.RefreshExpiresAt));
    }

    private static void DeleteCookie(HttpContext context) => context.Response.Cookies.Delete(RefreshCookieName, CookieOptions());
}
