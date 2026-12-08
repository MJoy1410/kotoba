using System.Diagnostics;
using System.Security.Claims;
using Kotoba.Api.Authentication;
using Kotoba.Api.Configuration;
using Kotoba.Application.Authentication.Google;
using Kotoba.Application.Authentication.Interfaces;
using Kotoba.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;

namespace Kotoba.Api.Endpoints.Authentication;

public static class GoogleAuthEndpoints
{
    public sealed record LinkGoogleRequest(string? Password);

    public static void MapGoogleEndpoints(this RouteGroupBuilder group)
    {
        group.MapPost("/google/start", StartAsync).AllowAnonymous().AddEndpointFilter<SessionRequestFilter>();
        group.MapPost("/google/link/start", StartLinkAsync).RequireAuthorization().AddEndpointFilter<SessionRequestFilter>();
        group.MapGet("/google/callback", CompleteAsync).AllowAnonymous();
    }

    private static Task<IResult> StartAsync(HttpContext context, IAuthenticationSchemeProvider schemes, GoogleFlowStore flows) =>
        ChallengeAsync(context, schemes, flows, null);

    private static async Task<IResult> StartLinkAsync(LinkGoogleRequest request, HttpContext context, IGoogleAuthentication google, IAuthenticationSchemeProvider schemes, GoogleFlowStore flows, CancellationToken cancellationToken)
    {
        var account = AccountFromPrincipal(context.User);
        if (account is null || !await google.VerifyLinkAsync(account, request.Password ?? "", cancellationToken))
            return Error(context, 401, "auth.invalid_credentials");
        return await ChallengeAsync(context, schemes, flows, account);
    }

    private static async Task<IResult> ChallengeAsync(HttpContext context, IAuthenticationSchemeProvider schemes, GoogleFlowStore flows, GoogleLinkContext? account)
    {
        var config = context.RequestServices.GetRequiredService<IConfiguration>();
        if (string.IsNullOrWhiteSpace(config["Authentication:Google:ClientId"]) || await schemes.GetSchemeAsync(GoogleDefaults.AuthenticationScheme) is null)
            return Error(context, 503, "google_unavailable");
        var id = flows.Create();
        if (id is null) return Error(context, 429, "oauth_busy");
        await context.SignOutAsync(GoogleAuthenticationConfiguration.ExternalScheme);
        var properties = new AuthenticationProperties { RedirectUri = "/api/auth/google/callback", IsPersistent = false };
        properties.Items["flow"] = id;
        properties.Items["intent"] = account is null ? "login" : "link";
        if (account is not null)
        {
            properties.Items["user"] = account.UserId.ToString();
            properties.Items["family"] = account.FamilyId.ToString();
            properties.Items["stamp"] = account.SecurityStamp;
        }
        return Results.Challenge(properties, [GoogleDefaults.AuthenticationScheme]);
    }

    private static async Task<IResult> CompleteAsync(HttpContext context, GoogleFlowStore flows, IGoogleAuthentication google, CancellationToken cancellationToken)
    {
        if (!context.Request.IsHttps) return Error(context, 400, "https_required");
        var external = await context.AuthenticateAsync(GoogleAuthenticationConfiguration.ExternalScheme);
        await context.SignOutAsync(GoogleAuthenticationConfiguration.ExternalScheme);
        var properties = external.Properties;
        if (!external.Succeeded || external.Principal is null || properties is null || !flows.Consume(properties.GetFlowValue("flow")))
            return Results.Redirect(GoogleAuthenticationConfiguration.ResultUrl(context, "invalid_external"));

        GoogleLinkContext? account = null;
        var intent = properties.GetFlowValue("intent");
        if (intent == "link")
        {
            if (!Guid.TryParse(properties.GetFlowValue("user"), out var userId)
                || !Guid.TryParse(properties.GetFlowValue("family"), out var familyId)
                || string.IsNullOrEmpty(properties.GetFlowValue("stamp")))
                return Results.Redirect(GoogleAuthenticationConfiguration.ResultUrl(context, "invalid_external"));
            account = new(userId, familyId, properties.Items["stamp"]!);
        }
        else if (intent != "login") return Results.Redirect(GoogleAuthenticationConfiguration.ResultUrl(context, "invalid_external"));

        var principal = external.Principal;
        var identity = new GoogleIdentity(principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? "", principal.FindFirstValue(ClaimTypes.Email) ?? "",
            principal.FindFirstValue(ClaimTypes.Name) ?? "", principal.FindFirstValue(GoogleAuthenticationConfiguration.VerifiedEmailClaim) == "true");
        var result = await google.CompleteAsync(identity, account, cancellationToken);
        if (result.Session is { } session) AuthSessionEndpoints.AppendCookie(context, session);
        var status = result.Status switch
        {
            GoogleLoginStatus.SignedIn => "signed_in", GoogleLoginStatus.Linked => "linked",
            GoogleLoginStatus.AccountLinkRequired => "account_link_required", GoogleLoginStatus.LinkConflict => "link_conflict",
            GoogleLoginStatus.InvalidAccount => "invalid_account", _ => "invalid_google_identity"
        };
        return Results.Redirect(GoogleAuthenticationConfiguration.ResultUrl(context, status));
    }

    private static GoogleLinkContext? AccountFromPrincipal(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue("sub"), out var userId) && Guid.TryParse(principal.FindFirstValue("sid"), out var familyId)
            && principal.FindFirstValue(JwtClaimNames.SecurityStamp) is { Length: > 0 } stamp ? new(userId, familyId, stamp) : null;

    private static IResult Error(HttpContext context, int status, string code) => Results.Problem(statusCode: status,
        title: "Google authentication could not be completed.", extensions: new Dictionary<string, object?>
        { ["code"] = code, ["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier });
}
