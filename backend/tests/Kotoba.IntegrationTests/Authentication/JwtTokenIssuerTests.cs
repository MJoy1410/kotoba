using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Kotoba.Application.Authorization;
using Kotoba.Infrastructure.Authentication;
using Kotoba.Infrastructure.Identity;
using Kotoba.Infrastructure.Persistence;
using Kotoba.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Kotoba.IntegrationTests.Authentication;

[Collection("Identity database")]
public class JwtTokenIssuerTests : IClassFixture<KotobaApiFactory>
{
    private readonly KotobaApiFactory _factory;

    public JwtTokenIssuerTests(KotobaApiFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData(RoleNames.Learner)]
    [InlineData(RoleNames.Moderator)]
    [InlineData(RoleNames.Admin)]
    public async Task CreatesSignedTokenWithExpectedClaims(string roleName)
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        var services = scope.ServiceProvider;
        var context = services.GetRequiredService<KotobaDbContext>();

        Assert.Equal(
            KotobaApiFactory.TestDatabaseName,
            context.Database.GetDbConnection().Database);

        await services.GetRequiredService<IdentitySeeder>().SeedAsync();

        await using var transaction = await context.Database.BeginTransactionAsync();

        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var issuer = services.GetRequiredService<JwtTokenIssuer>();
        var options = services.GetRequiredService<IOptions<JwtOptions>>().Value;

        var identifier = Guid.NewGuid().ToString("N");

        var user = new ApplicationUser
        {
            UserName = $"jwt-{identifier}",
            Email = $"jwt-{identifier}@example.test",
            DisplayName = "JWT issuer test"
        };

        var createResult = await userManager.CreateAsync(user, $"Aa1!{Guid.NewGuid():N}");

        Assert.True(
            createResult.Succeeded,
            string.Join("; ", createResult.Errors.Select(error => error.Code)));

        var roleResult = await userManager.AddToRoleAsync(user, roleName);

        Assert.True(
            roleResult.Succeeded,
            string.Join("; ", roleResult.Errors.Select(error => error.Code)));

        var sessionId = Guid.NewGuid();
        var response = await issuer.CreateAsync(user, sessionId);

        var validation = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Convert.FromBase64String(options.SigningKeyBase64)),
            RequireSignedTokens = true,
            ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
            ValidateIssuer = true,
            ValidIssuer = options.Issuer,
            ValidateAudience = true,
            ValidAudience = options.Audience,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = JwtClaimNames.Name,
            RoleClaimType = JwtClaimNames.Role
        };

        var handler = new JwtSecurityTokenHandler
        {
            MapInboundClaims = false
        };

        var principal = handler.ValidateToken(
            response.AccessToken,
            validation,
            out var validatedToken);

        var jwt = Assert.IsType<JwtSecurityToken>(validatedToken);

        Assert.True(principal.Identity?.IsAuthenticated == true);
        Assert.Equal(user.UserName, principal.Identity?.Name);
        Assert.True(principal.IsInRole(roleName));

        Assert.Equal(
            user.Id.ToString(),
            principal.FindFirstValue(JwtRegisteredClaimNames.Sub));

        Assert.Equal(
            sessionId.ToString(),
            principal.FindFirstValue(JwtClaimNames.SessionId));

        Assert.Equal(
            user.SecurityStamp,
            principal.FindFirstValue(JwtClaimNames.SecurityStamp));

        Assert.False(string.IsNullOrWhiteSpace(
            principal.FindFirstValue(JwtRegisteredClaimNames.Jti)));

        var expectedPermissions = RolePermissions.GetForRole(roleName)
            .OrderBy(permission => permission, StringComparer.Ordinal)
            .ToArray();

        var tokenPermissions = principal.FindAll(Permissions.ClaimType)
            .Select(claim => claim.Value)
            .OrderBy(permission => permission, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(expectedPermissions, tokenPermissions);

        Assert.Equal(
            tokenPermissions.Length,
            tokenPermissions.Distinct(StringComparer.Ordinal).Count());

        Assert.Equal(SecurityAlgorithms.HmacSha256, jwt.Header.Alg);
        Assert.Equal(options.Issuer, jwt.Issuer);
        Assert.Contains(options.Audience, jwt.Audiences);

        Assert.Equal(
            TimeSpan.FromMinutes(options.AccessTokenMinutes),
            jwt.ValidTo - jwt.ValidFrom);

        Assert.InRange(
            (response.ExpiresAt - jwt.ValidTo).TotalSeconds,
            0d,
            1d);

        Assert.Equal(user.Id, response.User.Id);
        Assert.Equal(user.Email, response.User.Email);
        Assert.Equal(user.DisplayName, response.User.DisplayName);
        Assert.Equal(roleName, Assert.Single(response.User.Roles));

        Assert.Equal(
            expectedPermissions,
            response.User.Permissions
                .OrderBy(permission => permission, StringComparer.Ordinal)
                .ToArray());

        var wrongKeyValidation = validation.Clone();

        wrongKeyValidation.IssuerSigningKey = new SymmetricSecurityKey(
            RandomNumberGenerator.GetBytes(32));

        Assert.ThrowsAny<SecurityTokenException>(() =>
        {
            handler.ValidateToken(
                response.AccessToken,
                wrongKeyValidation,
                out _);
        });

        await transaction.RollbackAsync();
    }
}