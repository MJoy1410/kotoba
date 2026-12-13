using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Kotoba.Application.Authorization;
using Kotoba.Application.Curriculum;
using Kotoba.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace Kotoba.Api.Configuration;

public sealed record MediaAccessPayload(Guid AssetId, Guid UserId, string Stamp, Guid SessionId, bool Editorial = false);

public sealed class MediaAccessTickets(IDataProtectionProvider provider)
{
    public const string Scheme = "MediaAccess";
    private readonly ITimeLimitedDataProtector protector = provider.CreateProtector("Kotoba.MediaAccess.v1").ToTimeLimitedDataProtector();
    public static string CookieName(Guid id, bool editorial = false) => $"kotoba.media.{(editorial ? "editorial." : "")}{id:N}";
    public static string ContentPath(Guid id, bool editorial = false) => $"/api/{(editorial ? "admin/" : "")}media/{id}/content";
    public (string Token, DateTimeOffset ExpiresAt) Create(Guid assetId, CurriculumActor actor, bool editorial = false)
    {
        var expires = DateTimeOffset.UtcNow.AddMinutes(5);
        return (protector.Protect(JsonSerializer.Serialize(new MediaAccessPayload(assetId, actor.Id, actor.Stamp, actor.FamilyId, editorial)), expires), expires);
    }
    public MediaAccessPayload? Read(string token)
    {
        try { return JsonSerializer.Deserialize<MediaAccessPayload>(protector.Unprotect(token)); }
        catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or JsonException or FormatException) { return null; }
    }
}

public sealed class MediaAccessHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, MediaAccessTickets tickets)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Guid.TryParse(Request.RouteValues["id"]?.ToString(), out var id)) return Task.FromResult(AuthenticateResult.NoResult());
        var editorial = Request.Path == MediaAccessTickets.ContentPath(id, true);
        if (!editorial && Request.Path != MediaAccessTickets.ContentPath(id)) return Task.FromResult(AuthenticateResult.NoResult());
        var token = Request.Cookies[MediaAccessTickets.CookieName(id, editorial)];
        var payload = token is null ? null : tickets.Read(token);
        if (payload is null || payload.AssetId != id || payload.Editorial != editorial) return Task.FromResult(AuthenticateResult.NoResult());
        var claims = new[] { new Claim(JwtRegisteredClaimNames.Sub, payload.UserId.ToString()), new Claim(JwtClaimNames.SecurityStamp, payload.Stamp), new Claim(JwtClaimNames.SessionId, payload.SessionId.ToString()), new Claim(Permissions.ClaimType, editorial ? Permissions.MediaUpload : Permissions.LearningUse) };
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, MediaAccessTickets.Scheme)), MediaAccessTickets.Scheme)));
    }
}
