using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Kotoba.Application.Authentication.Shared;
using Kotoba.Application.Authorization;
using Kotoba.Infrastructure.Authentication;
using Kotoba.Infrastructure.Identity;
using Kotoba.Infrastructure.Persistence;
using Kotoba.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Kotoba.IntegrationTests.Authentication;

[Collection("Identity database")]
public class AuthMeTests : IClassFixture<KotobaApiFactory>
{
    private readonly KotobaApiFactory _factory;

    public AuthMeTests(KotobaApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task RejectsRequestWithoutBearerToken()
    {
        using var client = _factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false
            });

        using var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        Assert.Contains(
            response.Headers.WwwAuthenticate,
            challenge => challenge.Scheme == "Bearer");
    }

    [Theory]
    [InlineData("valid")]
    [InlineData("inactive")]
    [InlineData("locked-out")]
    [InlineData("security-stamp")]
    [InlineData("session-revoked")]
    [InlineData("wrong-key")]
    [InlineData("wrong-issuer")]
    [InlineData("wrong-audience")]
    [InlineData("expired")]
    [InlineData("missing-sub")]
    [InlineData("invalid-sub")]
    [InlineData("empty-sub")]
    [InlineData("unknown-user")]
    [InlineData("missing-sid")]
    [InlineData("empty-sid")]
    [InlineData("duplicate-sid")]
    [InlineData("unknown-family")]
    [InlineData("missing-stamp")]
    [InlineData("wrong-stamp")]
    [InlineData("duplicate-stamp")]
    [InlineData("missing-exp")]
    [InlineData("future-nbf")]
    [InlineData("unsigned")]
    public async Task ValidatesBearerTokenAndCurrentUser(string scenario)
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        var services = scope.ServiceProvider;
        var context = services.GetRequiredService<KotobaDbContext>();

        Assert.Equal(
            KotobaApiFactory.TestDatabaseName,
            context.Database.GetDbConnection().Database);

        await services.GetRequiredService<IdentitySeeder>().SeedAsync();

        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var issuer = services.GetRequiredService<JwtTokenIssuer>();

        var identifier = Guid.NewGuid().ToString("N");

        var user = new ApplicationUser
        {
            UserName = $"http-{identifier}",
            Email = $"http-{identifier}@example.test",
            DisplayName = "HTTP authentication test"
        };

        try
        {
            var createResult = await userManager.CreateAsync(
                user,
                $"Aa1!{Guid.NewGuid():N}");

            Assert.True(
                createResult.Succeeded,
                string.Join("; ", createResult.Errors.Select(error => error.Code)));

            var roleResult = await userManager.AddToRoleAsync(
                user,
                RoleNames.Learner);

            Assert.True(
                roleResult.Succeeded,
                string.Join("; ", roleResult.Errors.Select(error => error.Code)));

            var familyId = Guid.NewGuid();
            var now = DateTime.UtcNow;

            context.RefreshTokens.Add(new RefreshToken
            {
                UserId = user.Id,
                FamilyId = familyId,
                TokenHash = Convert.ToHexString(
                    SHA256.HashData(RandomNumberGenerator.GetBytes(32))),
                CreatedAt = now,
                ExpiresAt = now.AddHours(1)
            });

            await context.SaveChangesAsync();

            var auth = await issuer.CreateAsync(user, familyId);

            using var client = _factory.CreateClient(
                new WebApplicationFactoryClientOptions
                {
                    AllowAutoRedirect = false
                });

            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                "/api/auth/me");

            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                auth.AccessToken);

            using var response = await client.SendAsync(request);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(
                "application/json",
                response.Content.Headers.ContentType?.MediaType);

            var body = await response.Content
                .ReadFromJsonAsync<AuthUserResponse>();

            Assert.NotNull(body);
            Assert.Equal(user.Id, body.Id);
            Assert.Equal(user.Email, body.Email);
            Assert.Equal(user.DisplayName, body.DisplayName);
            Assert.Equal(RoleNames.Learner, Assert.Single(body.Roles));

            var expectedPermissions = new[]
            {
                Permissions.AiUse,
                Permissions.LearningUse
            };

            Assert.Equal(
                expectedPermissions.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                body.Permissions.OrderBy(x => x, StringComparer.Ordinal).ToArray());

            using var document = JsonDocument.Parse(
                await response.Content.ReadAsStringAsync());

            var propertyNames = document.RootElement
                .EnumerateObject()
                .Select(property => property.Name)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();

            Assert.Equal(
                new[] { "displayName", "email", "id", "permissions", "roles" },
                propertyNames);

            if (scenario == "valid")
            {
                return;
            }

            IdentityResult? updateResult = null;

            var tokenForRejectedRequest = auth.AccessToken;

            switch (scenario)
            {
                case "inactive":
                    user.IsActive = false;
                    user.UpdatedAt = DateTime.UtcNow;

                    updateResult = await userManager.UpdateAsync(user);
                    break;

                case "locked-out":
                    Assert.True(user.LockoutEnabled);

                    updateResult = await userManager.SetLockoutEndDateAsync(
                        user,
                        DateTimeOffset.UtcNow.AddMinutes(10));
                    break;

                case "security-stamp":
                    updateResult = await userManager.UpdateSecurityStampAsync(user);
                    break;

                case "session-revoked":
                    var tokens = await context.RefreshTokens
                        .Where(x => x.UserId == user.Id && x.FamilyId == familyId)
                        .ToListAsync();

                    Assert.Single(tokens);

                    var revokedAt = DateTime.UtcNow;

                    foreach (var token in tokens)
                    {
                        token.RevokedAt = revokedAt;
                        token.RevokedReason = "integration_test";
                        token.Version = Guid.NewGuid();
                    }

                    await context.SaveChangesAsync();
                    break;

                case "wrong-key":
                case "wrong-issuer":
                case "wrong-audience":
                case "expired":
                case "missing-sub":
                case "invalid-sub":
                case "empty-sub":
                case "unknown-user":
                case "missing-sid":
                case "empty-sid":
                case "duplicate-sid":
                case "unknown-family":
                case "missing-stamp":
                case "wrong-stamp":
                case "duplicate-stamp":
                case "missing-exp":
                case "future-nbf":
                case "unsigned":
                    var jwtOptions = services
                        .GetRequiredService<IOptions<JwtOptions>>()
                        .Value;

                    tokenForRejectedRequest = CreateInvalidToken(
                        auth.AccessToken,
                        jwtOptions,
                        scenario);
                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(scenario));
            }

            if (updateResult is not null)
            {
                Assert.True(
                    updateResult.Succeeded,
                    string.Join("; ", updateResult.Errors.Select(error => error.Code)));
            }

            var originalToken = new JwtSecurityTokenHandler()
                .ReadJwtToken(auth.AccessToken);

            Assert.True(
                originalToken.ValidTo > DateTime.UtcNow,
                "The original JWT must still be unexpired.");

            using var rejectedRequest = new HttpRequestMessage(
                HttpMethod.Get,
                "/api/auth/me");

            rejectedRequest.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                tokenForRejectedRequest);

            using var rejectedResponse = await client.SendAsync(rejectedRequest);

            Assert.Equal(
                HttpStatusCode.Unauthorized,
                rejectedResponse.StatusCode);

            Assert.Contains(
                rejectedResponse.Headers.WwwAuthenticate,
                challenge => challenge.Scheme == "Bearer");

        }
        finally
        {
            await using var cleanupScope = _factory.Services.CreateAsyncScope();

            var cleanupContext = cleanupScope.ServiceProvider
                .GetRequiredService<KotobaDbContext>();

            Assert.Equal(
                KotobaApiFactory.TestDatabaseName,
                cleanupContext.Database.GetDbConnection().Database);

            await cleanupContext.RefreshTokens
                .Where(x => x.UserId == user.Id)
                .ExecuteDeleteAsync();

            await cleanupContext.Users
                .Where(x => x.Id == user.Id)
                .ExecuteDeleteAsync();
        }
    }
    private static string CreateInvalidToken(string accessToken, JwtOptions options, string scenario)
    {
        var handler = new JwtSecurityTokenHandler();
        var original = handler.ReadJwtToken(accessToken);
        var payload = new JwtPayload();

        foreach (var entry in original.Payload)
        {
            payload[entry.Key] = entry.Value;
        }

        var keyBytes = Convert.FromBase64String(options.SigningKeyBase64);

        switch (scenario)
        {
            case "missing-sub": payload.Remove(JwtRegisteredClaimNames.Sub); break;
            case "invalid-sub": payload[JwtRegisteredClaimNames.Sub] = "invalid-guid"; break;
            case "empty-sub": payload[JwtRegisteredClaimNames.Sub] = Guid.Empty.ToString(); break;
            case "unknown-user": payload[JwtRegisteredClaimNames.Sub] = Guid.NewGuid().ToString(); break;
            case "missing-sid": payload.Remove(JwtClaimNames.SessionId); break;
            case "empty-sid": payload[JwtClaimNames.SessionId] = Guid.Empty.ToString(); break;
            case "duplicate-sid": payload[JwtClaimNames.SessionId] = new[] { original.Payload[JwtClaimNames.SessionId].ToString()!, Guid.NewGuid().ToString() }; break;
            case "unknown-family": payload[JwtClaimNames.SessionId] = Guid.NewGuid().ToString(); break;
            case "missing-stamp": payload.Remove(JwtClaimNames.SecurityStamp); break;
            case "wrong-stamp": payload[JwtClaimNames.SecurityStamp] = Guid.NewGuid().ToString(); break;
            case "duplicate-stamp": payload[JwtClaimNames.SecurityStamp] = new[] { original.Payload[JwtClaimNames.SecurityStamp].ToString()!, "other-stamp" }; break;
            case "missing-exp": payload.Remove(JwtRegisteredClaimNames.Exp); break;
            case "future-nbf": payload[JwtRegisteredClaimNames.Nbf] = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds(); break;
            case "unsigned": return handler.WriteToken(new JwtSecurityToken(new JwtHeader(), payload));
            case "wrong-key":
                keyBytes = RandomNumberGenerator.GetBytes(keyBytes.Length);
                break;

            case "wrong-issuer":
                payload[JwtRegisteredClaimNames.Iss] = $"{options.Issuer}.invalid";
                break;

            case "wrong-audience":
                payload[JwtRegisteredClaimNames.Aud] = $"{options.Audience}.invalid";
                break;

            case "expired":
                var now = DateTimeOffset.UtcNow;

                payload[JwtRegisteredClaimNames.Iat] =
                    now.AddMinutes(-10).ToUnixTimeSeconds();

                payload[JwtRegisteredClaimNames.Nbf] =
                    now.AddMinutes(-10).ToUnixTimeSeconds();

                payload[JwtRegisteredClaimNames.Exp] =
                    now.AddMinutes(-5).ToUnixTimeSeconds();
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(scenario));
        }

        var signingCredentials = new SigningCredentials(
            new SymmetricSecurityKey(keyBytes),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            new JwtHeader(signingCredentials),
            payload);

        return handler.WriteToken(token);
    }
}
