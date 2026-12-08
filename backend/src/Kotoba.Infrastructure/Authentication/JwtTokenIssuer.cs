using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Kotoba.Application.Authentication.Shared;
using Kotoba.Application.Authorization;
using Kotoba.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Kotoba.Infrastructure.Authentication;

public sealed class JwtTokenIssuer
{
    private readonly JwtOptions _options;
    private readonly IdentityOptions _identityOptions;
    private readonly IUserClaimsPrincipalFactory<ApplicationUser> _principalFactory;
    private readonly SigningCredentials _signingCredentials;

    public JwtTokenIssuer(IOptions<JwtOptions> options, IOptions<IdentityOptions> identityOptions, IUserClaimsPrincipalFactory<ApplicationUser> principalFactory)
    {
        _options = options.Value;
        _identityOptions = identityOptions.Value;
        _principalFactory = principalFactory;

        var keyBytes = Convert.FromBase64String(_options.SigningKeyBase64);
        var signingKey = new SymmetricSecurityKey(keyBytes);

        _signingCredentials = new SigningCredentials(
            signingKey,
            SecurityAlgorithms.HmacSha256);
    }

    public async Task<AuthResponse> CreateAsync(ApplicationUser user, Guid sessionId)
    {
        ArgumentNullException.ThrowIfNull(user);

        if (sessionId == Guid.Empty)
        {
            throw new ArgumentException(
                "Session ID must not be empty.",
                nameof(sessionId));
        }

        var principal = await _principalFactory.CreateAsync(user);
        var claimOptions = _identityOptions.ClaimsIdentity;

        var userName = principal.FindFirstValue(claimOptions.UserNameClaimType)
            ?? throw new InvalidOperationException("User name is missing.");

        var securityStamp = principal.FindFirstValue(claimOptions.SecurityStampClaimType)
            ?? throw new InvalidOperationException("Security stamp is missing.");

        var email = user.Email
            ?? throw new InvalidOperationException("User email is missing.");

        var roles = principal.FindAll(claimOptions.RoleClaimType)
            .Select(claim => claim.Value)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var permissions = principal.FindAll(Permissions.ClaimType)
            .Select(claim => claim.Value)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var now = DateTime.UtcNow;
        var expiresAt = now.AddMinutes(_options.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new(
                JwtRegisteredClaimNames.Iat,
                new DateTimeOffset(now).ToUnixTimeSeconds()
                    .ToString(CultureInfo.InvariantCulture),
                ClaimValueTypes.Integer64),
            new(JwtClaimNames.Name, userName),
            new(JwtClaimNames.SecurityStamp, securityStamp),
            new(JwtClaimNames.SessionId, sessionId.ToString())
        };

        claims.AddRange(
            roles.Select(role => new Claim(JwtClaimNames.Role, role)));

        claims.AddRange(
            permissions.Select(permission =>
                new Claim(Permissions.ClaimType, permission)));

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now,
            expires: expiresAt,
            signingCredentials: _signingCredentials);

        var accessToken = new JwtSecurityTokenHandler().WriteToken(token);

        var userResponse = new AuthUserResponse(
            user.Id,
            email,
            user.DisplayName,
            roles,
            permissions);

        return new AuthResponse(accessToken, expiresAt, userResponse);
    }
}
