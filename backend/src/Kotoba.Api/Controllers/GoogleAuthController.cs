using System.Security.Claims;
using Kotoba.Api.Authentication;
using Kotoba.Api.Configuration;
using Kotoba.Api.ErrorHandling;
using Kotoba.Api.Filters;
using Kotoba.Application.Authentication.Google;
using Kotoba.Application.Authentication.Interfaces;
using Kotoba.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kotoba.Api.Controllers;

[ApiController]
[Route("api/auth/google")]
public sealed class GoogleAuthController(IGoogleAuthentication google, IAuthenticationSchemeProvider schemes, GoogleFlowStore flows, IConfiguration configuration) : ControllerBase
{
    public sealed record LinkGoogleRequest(string? Password);

    [HttpPost("start")]
    [AllowAnonymous]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public Task<IActionResult> Start() => BeginAsync(null);

    [HttpPost("link/start")]
    [Authorize]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> StartLink([FromBody] LinkGoogleRequest request, CancellationToken cancellationToken)
    {
        var account = AccountFromPrincipal(User);
        if (account is null || !await google.VerifyLinkAsync(account, request.Password ?? "", cancellationToken))
            return Error(401, "auth.invalid_credentials");
        return await BeginAsync(account);
    }

    [HttpGet("callback")]
    [AllowAnonymous]
    public async Task<IActionResult> Complete(CancellationToken cancellationToken)
    {
        if (!Request.IsHttps) return Error(400, "https_required");
        var external = await HttpContext.AuthenticateAsync(GoogleAuthenticationConfiguration.ExternalScheme);
        await HttpContext.SignOutAsync(GoogleAuthenticationConfiguration.ExternalScheme);
        var properties = external.Properties;
        if (!external.Succeeded || external.Principal is null || properties is null || !flows.Consume(properties.GetFlowValue("flow")))
            return Redirect(GoogleAuthenticationConfiguration.ResultUrl(HttpContext, "invalid_external"));

        GoogleLinkContext? account = null;
        var intent = properties.GetFlowValue("intent");
        if (intent == "link")
        {
            if (!Guid.TryParse(properties.GetFlowValue("user"), out var userId)
                || !Guid.TryParse(properties.GetFlowValue("family"), out var familyId)
                || string.IsNullOrEmpty(properties.GetFlowValue("stamp")))
                return Redirect(GoogleAuthenticationConfiguration.ResultUrl(HttpContext, "invalid_external"));
            account = new(userId, familyId, properties.Items["stamp"]!);
        }
        else if (intent != "login") return Redirect(GoogleAuthenticationConfiguration.ResultUrl(HttpContext, "invalid_external"));

        var principal = external.Principal;
        var identity = new GoogleIdentity(principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? "", principal.FindFirstValue(ClaimTypes.Email) ?? "",
            principal.FindFirstValue(ClaimTypes.Name) ?? "", principal.FindFirstValue(GoogleAuthenticationConfiguration.VerifiedEmailClaim) == "true");
        var result = await google.CompleteAsync(identity, account, cancellationToken);
        if (result.Session is { } session) RefreshCookie.Append(HttpContext, session);
        var status = result.Status switch
        {
            GoogleLoginStatus.SignedIn => "signed_in", GoogleLoginStatus.Linked => "linked",
            GoogleLoginStatus.AccountLinkRequired => "account_link_required", GoogleLoginStatus.LinkConflict => "link_conflict",
            GoogleLoginStatus.InvalidAccount => "invalid_account", _ => "invalid_google_identity"
        };
        return Redirect(GoogleAuthenticationConfiguration.ResultUrl(HttpContext, status));
    }

    private async Task<IActionResult> BeginAsync(GoogleLinkContext? account)
    {
        if (string.IsNullOrWhiteSpace(configuration["Authentication:Google:ClientId"]) || await schemes.GetSchemeAsync(GoogleDefaults.AuthenticationScheme) is null)
            return Error(503, "google_unavailable");
        var id = flows.Create();
        if (id is null) return Error(429, "oauth_busy");
        await HttpContext.SignOutAsync(GoogleAuthenticationConfiguration.ExternalScheme);
        var properties = new AuthenticationProperties { RedirectUri = "/api/auth/google/callback", IsPersistent = false };
        properties.Items["flow"] = id;
        properties.Items["intent"] = account is null ? "login" : "link";
        if (account is not null)
        {
            properties.Items["user"] = account.UserId.ToString();
            properties.Items["family"] = account.FamilyId.ToString();
            properties.Items["stamp"] = account.SecurityStamp;
        }
        return Challenge(properties, GoogleDefaults.AuthenticationScheme);
    }

    private static GoogleLinkContext? AccountFromPrincipal(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue("sub"), out var userId) && Guid.TryParse(principal.FindFirstValue("sid"), out var familyId)
            && principal.FindFirstValue(JwtClaimNames.SecurityStamp) is { Length: > 0 } stamp ? new(userId, familyId, stamp) : null;

    private IActionResult Error(int status, string code) => ApiProblemResults.Problem(HttpContext, status, code, "Google authentication could not be completed.");
}
