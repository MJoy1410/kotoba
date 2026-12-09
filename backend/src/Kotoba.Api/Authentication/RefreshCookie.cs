using Kotoba.Application.Authentication.Shared;

namespace Kotoba.Api.Authentication;

public static class RefreshCookie
{
    public const string Name = "__Host-kotoba-refresh";

    public static void Append(HttpContext context, SessionResult result)
    {
        if (result.Status != SessionStatus.Succeeded || result.RefreshToken is null)
            throw new InvalidOperationException("Cannot set cookie without a successful session.");
        context.Response.Cookies.Append(Name, result.RefreshToken, Options(result.RefreshExpiresAt));
    }

    public static void Delete(HttpContext context) => context.Response.Cookies.Delete(Name, Options());

    private static CookieOptions Options(DateTime? expiresAt = null) => new()
    {
        HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/",
        Expires = expiresAt is { } value ? new DateTimeOffset(value) : null
    };
}
