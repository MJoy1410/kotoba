using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Kotoba.Application.Authentication.Shared;
using Kotoba.Infrastructure.Identity;
using Kotoba.Infrastructure.Persistence;
using Kotoba.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Security.Claims;
using Kotoba.Application.Authorization;
using Microsoft.Extensions.Logging;

namespace Kotoba.IntegrationTests.Authentication;

[Collection("Identity database")]
public sealed class AuthSessionTests(KotobaApiFactory factory) : IClassFixture<KotobaApiFactory>, IAsyncLifetime
{
    private const string CookieName = "__Host-kotoba-refresh";
    private readonly string _email = $"Session-{Guid.NewGuid():N}@example.test";
    private readonly string _password = $"  passphrase-{Guid.NewGuid():N}  ";

    public async Task InitializeAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = Context(scope.ServiceProvider);
        await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync();
        using var client = Client();
        using var response = await client.PostAsJsonAsync("/api/auth/register", new { email = _email, password = _password, displayName = "Session tester" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    public async Task DisposeAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = Context(scope.ServiceProvider);
        var ids = await context.Users.Where(user => user.Email == _email).Select(user => user.Id).ToArrayAsync();
        await context.RefreshTokens.Where(row => ids.Contains(row.UserId)).ExecuteDeleteAsync();
        await context.Users.Where(user => ids.Contains(user.Id)).ExecuteDeleteAsync();
    }

    [Fact]
    public async Task LoginRotationReplayAndLogoutEnforceFamilyLifecycle()
    {
        using var client = Client();
        var (auth, cookie) = await LoginAsync(client);
        Assert.Equal("Learner", Assert.Single(auth.User.Roles));
        Assert.Equal(HttpStatusCode.OK, await MeAsync(client, auth.AccessToken));

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = Context(scope.ServiceProvider);
            var row = await context.RefreshTokens.SingleAsync(row => row.UserId == auth.User.Id);
            Assert.Equal(Hash(cookie), row.TokenHash);
            Assert.NotEqual(cookie.Split('=')[1], row.TokenHash);
            Assert.InRange(row.ExpiresAt - row.CreatedAt, TimeSpan.FromDays(6.99), TimeSpan.FromDays(7.01));
            Assert.Equal(1, await context.UserTokens.CountAsync(row => row.UserId == auth.User.Id));
        }

        using var rotated = await SendAsync(client, "refresh", cookie);
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var newCookie = Cookie(rotated);
        Assert.NotEqual(cookie, newCookie);
        var newAuth = (await rotated.Content.ReadFromJsonAsync<AuthResponse>())!;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var rows = await Context(scope.ServiceProvider).RefreshTokens.Where(row => row.UserId == auth.User.Id).ToArrayAsync();
            Assert.Equal(2, rows.Length);
            var old = rows.Single(row => row.TokenHash == Hash(cookie));
            var next = rows.Single(row => row.TokenHash == Hash(newCookie));
            Assert.NotNull(old.UsedAt);
            Assert.Equal(next.Id, old.ReplacedById);
            Assert.Equal(old.FamilyId, next.FamilyId);
            Assert.Equal(old.ExpiresAt, next.ExpiresAt);
        }
        using var replay = await SendAsync(client, "refresh", cookie);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Contains("expires=", Assert.Single(replay.Headers.GetValues("Set-Cookie")));
        Assert.Equal(HttpStatusCode.Unauthorized, await MeAsync(client, newAuth.AccessToken));
        using var revoked = await SendAsync(client, "refresh", newCookie);
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);

        var (otherAuth, otherCookie) = await LoginAsync(client);
        using var logout = await SendAsync(client, "logout", otherCookie);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await MeAsync(client, otherAuth.AccessToken));
        using var repeatLogout = await SendAsync(client, "logout", otherCookie);
        using var emptyLogout = await SendAsync(client, "logout", null);
        Assert.Equal(HttpStatusCode.NoContent, repeatLogout.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, emptyLogout.StatusCode);
    }

    [Theory]
    [InlineData("inactive")]
    [InlineData("lockout")]
    [InlineData("stamp")]
    [InlineData("expired")]
    [InlineData("missing-snapshot")]
    public async Task RefreshRejectsInvalidAccountOrSession(string scenario)
    {
        using var client = Client();
        var (auth, cookie) = await LoginAsync(client);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = Context(scope.ServiceProvider);
            var user = await context.Users.SingleAsync(user => user.Id == auth.User.Id);
            switch (scenario)
            {
                case "inactive": user.IsActive = false; break;
                case "lockout": user.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(5); break;
                case "stamp": user.SecurityStamp = Guid.NewGuid().ToString(); break;
                case "missing-snapshot":
                    await context.UserTokens.Where(row => row.UserId == user.Id).ExecuteDeleteAsync();
                    break;
                case "expired":
                    var row = await context.RefreshTokens.SingleAsync(row => row.UserId == user.Id);
                    row.CreatedAt = DateTime.UtcNow.AddDays(-8);
                    row.ExpiresAt = DateTime.UtcNow.AddDays(-1);
                    break;
            }
            await context.SaveChangesAsync();
        }
        using var response = await SendAsync(client, "refresh", cookie);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await MeAsync(client, auth.AccessToken));
    }

    [Fact]
    public async Task ConcurrentRefreshHasOneWinnerAndReplayRevokesItsSession()
    {
        using var client = Client();
        var (auth, cookie) = await LoginAsync(client);
        var responses = await Task.WhenAll(SendAsync(client, "refresh", cookie), SendAsync(client, "refresh", cookie));
        try
        {
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Unauthorized);
            var winner = await responses.Single(response => response.IsSuccessStatusCode).Content.ReadFromJsonAsync<AuthResponse>();
            Assert.Equal(HttpStatusCode.Unauthorized, await MeAsync(client, winner!.AccessToken));
            await using var scope = factory.Services.CreateAsyncScope();
            var context = Context(scope.ServiceProvider);
            Assert.False(await context.RefreshTokens.AnyAsync(row => row.UserId == auth.User.Id && row.RevokedAt == null));
        }
        finally { foreach (var response in responses) response.Dispose(); }
    }

    [Fact]
    public async Task FiveWrongPasswordsLockAccountAndNeverCreateSessions()
    {
        using var client = Client();
        for (var i = 0; i < 5; i++)
        {
            using var failed = await client.PostAsJsonAsync("/api/auth/login", new { email = _email, password = "wrong" });
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
            Assert.False(failed.Headers.Contains("Set-Cookie"));
        }
        using var locked = await client.PostAsJsonAsync("/api/auth/login", new { email = _email, password = _password });
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
        using var unknown = await client.PostAsJsonAsync("/api/auth/login", new { email = "unknown@example.test", password = _password });
        using var knownJson = JsonDocument.Parse(await locked.Content.ReadAsStringAsync());
        using var unknownJson = JsonDocument.Parse(await unknown.Content.ReadAsStringAsync());
        Assert.Equal(knownJson.RootElement.GetProperty("code").GetString(), unknownJson.RootElement.GetProperty("code").GetString());
        await using var scope = factory.Services.CreateAsyncScope();
        var context = Context(scope.ServiceProvider);
        var user = await context.Users.SingleAsync(user => user.Email == _email);
        Assert.True(user.LockoutEnd > DateTimeOffset.UtcNow);
        Assert.False(await context.RefreshTokens.AnyAsync(row => row.UserId == user.Id));
    }

    [Theory]
    [InlineData(RoleNames.Moderator)]
    [InlineData(RoleNames.Admin)]
    public async Task RealLoginIncludesRolePermissionsAndInvalidationRejectsOldJwt(string role)
    {
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            _ = Context(scope.ServiceProvider);
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = (await manager.FindByEmailAsync(_email))!;
            Assert.True((await manager.AddToRoleAsync(user, role)).Succeeded);
        }
        using var client = Client();
        var (auth, cookie) = await LoginAsync(client, expectedRole: role);
        Assert.Contains(Permissions.ContentPublish, auth.User.Permissions);
        Assert.Equal(HttpStatusCode.OK, await MeAsync(client, auth.AccessToken));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = Context(scope.ServiceProvider);
            await using var transaction = await context.Database.BeginTransactionAsync();
            await scope.ServiceProvider.GetRequiredService<RoleSessionInvalidator>().InvalidateAsync(role);
            await transaction.CommitAsync();
        }
        Assert.Equal(HttpStatusCode.Unauthorized, await MeAsync(client, auth.AccessToken));
        using var refresh = await SendAsync(client, "refresh", cookie);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task TokenIssuingFailureRollsBackLoginAndRotation()
    {
        using var broken = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IUserClaimsPrincipalFactory<ApplicationUser>>();
            services.AddScoped<IUserClaimsPrincipalFactory<ApplicationUser>, BrokenPrincipalFactory>();
        }));
        using var brokenClient = broken.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost:7041"), HandleCookies = false
        });
        brokenClient.DefaultRequestHeaders.Add("Origin", "https://localhost:5173");
        using var failedLogin = await brokenClient.PostAsJsonAsync("/api/auth/login", new { email = _email, password = _password });
        Assert.Equal(HttpStatusCode.InternalServerError, failedLogin.StatusCode);
        Assert.False(failedLogin.Headers.Contains("Set-Cookie"));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = Context(scope.ServiceProvider);
            var user = await context.Users.SingleAsync(user => user.Email == _email);
            Assert.False(await context.RefreshTokens.AnyAsync(row => row.UserId == user.Id));
            Assert.False(await context.UserTokens.AnyAsync(row => row.UserId == user.Id));
        }
        using var client = Client();
        var (auth, cookie) = await LoginAsync(client);
        using var failedRefresh = await SendAsync(brokenClient, "refresh", cookie);
        Assert.Equal(HttpStatusCode.InternalServerError, failedRefresh.StatusCode);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var rows = await Context(scope.ServiceProvider).RefreshTokens.Where(row => row.UserId == auth.User.Id).ToArrayAsync();
            var row = Assert.Single(rows);
            Assert.Null(row.UsedAt);
            Assert.Null(row.RevokedAt);
            Assert.Null(row.ReplacedById);
        }
        using var retry = await SendAsync(client, "refresh", cookie);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
    }

    [Fact]
    public async Task LogoutRacingRefreshCannotLeaveALiveFamily()
    {
        using var client = Client();
        var (auth, cookie) = await LoginAsync(client);
        var responses = await Task.WhenAll(SendAsync(client, "refresh", cookie), SendAsync(client, "logout", cookie));
        try
        {
            Assert.Equal(HttpStatusCode.NoContent, responses[1].StatusCode);
            Assert.Contains(responses[0].StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Unauthorized });
            Assert.Equal(HttpStatusCode.Unauthorized, await MeAsync(client, auth.AccessToken));
            await using var scope = factory.Services.CreateAsyncScope();
            Assert.False(await Context(scope.ServiceProvider).RefreshTokens.AnyAsync(row => row.UserId == auth.User.Id && row.RevokedAt == null));
        }
        finally { foreach (var response in responses) response.Dispose(); }
    }

    [Fact]
    public async Task LogoutOnlyRevokesItsFamilyAndRotationKeepsExistingAccessTokenValid()
    {
        using var client = Client();
        var (first, firstCookie) = await LoginAsync(client);
        var (second, secondCookie) = await LoginAsync(client);
        using var rotation = await SendAsync(client, "refresh", firstCookie);
        Assert.Equal(HttpStatusCode.OK, rotation.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await MeAsync(client, first.AccessToken));
        // Logout with the old cookie must also find/revoke the rotated leaf.
        using var logout = await SendAsync(client, "logout", firstCookie);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await MeAsync(client, first.AccessToken));
        Assert.Equal(HttpStatusCode.OK, await MeAsync(client, second.AccessToken));
        using var refreshSecond = await SendAsync(client, "refresh", secondCookie);
        Assert.Equal(HttpStatusCode.OK, refreshSecond.StatusCode);
        using var refreshFirst = await SendAsync(client, "refresh", Cookie(rotation));
        Assert.Equal(HttpStatusCode.Unauthorized, refreshFirst.StatusCode);
    }

    [Fact]
    public async Task ChangingRolePermissionsRejectsOldJwtAndNewLoginUsesCurrentPermissions()
    {
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            _ = Context(scope.ServiceProvider);
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = (await manager.FindByEmailAsync(_email))!;
            Assert.True((await manager.AddToRoleAsync(user, RoleNames.Moderator)).Succeeded);
        }
        using var client = Client();
        var (before, cookie) = await LoginAsync(client, RoleNames.Moderator);
        Assert.Contains(Permissions.ContentPublish, before.User.Permissions);
        try
        {
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var context = Context(scope.ServiceProvider);
                await using var transaction = await context.Database.BeginTransactionAsync();
                var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
                var moderator = (await roles.FindByNameAsync(RoleNames.Moderator))!;
                Assert.True((await roles.RemoveClaimAsync(moderator, new Claim(Permissions.ClaimType, Permissions.ContentPublish))).Succeeded);
                await scope.ServiceProvider.GetRequiredService<RoleSessionInvalidator>().InvalidateAsync(RoleNames.Moderator);
                await transaction.CommitAsync();
            }
            Assert.True(before.ExpiresAt > DateTime.UtcNow);
            Assert.Equal(HttpStatusCode.Unauthorized, await MeAsync(client, before.AccessToken));
            using var oldRefresh = await SendAsync(client, "refresh", cookie);
            Assert.Equal(HttpStatusCode.Unauthorized, oldRefresh.StatusCode);
            var (after, _) = await LoginAsync(client, RoleNames.Moderator);
            Assert.DoesNotContain(Permissions.ContentPublish, after.User.Permissions);
            Assert.Equal(HttpStatusCode.OK, await MeAsync(client, after.AccessToken));
        }
        finally
        {
            await using var scope = factory.Services.CreateAsyncScope();
            _ = Context(scope.ServiceProvider);
            await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync();
        }
    }

    [Fact]
    public async Task RemovingModeratorWithStampChangeRejectsOldJwtAndNewLoginIsLearner()
    {
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            _ = Context(scope.ServiceProvider);
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await manager.AddToRoleAsync((await manager.FindByEmailAsync(_email))!, RoleNames.Moderator)).Succeeded);
        }
        using var client = Client();
        var (before, cookie) = await LoginAsync(client, RoleNames.Moderator);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = Context(scope.ServiceProvider);
            await using var transaction = await context.Database.BeginTransactionAsync();
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = (await manager.FindByEmailAsync(_email))!;
            Assert.True((await manager.RemoveFromRoleAsync(user, RoleNames.Moderator)).Succeeded);
            Assert.True((await manager.UpdateSecurityStampAsync(user)).Succeeded);
            var now = DateTime.UtcNow;
            var version = Guid.NewGuid();
            await context.RefreshTokens.Where(row => row.UserId == user.Id && row.RevokedAt == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.RevokedAt, now)
                    .SetProperty(row => row.RevokedReason, "user_roles_changed").SetProperty(row => row.Version, version));
            await transaction.CommitAsync();
        }
        Assert.True(before.ExpiresAt > DateTime.UtcNow);
        Assert.Equal(HttpStatusCode.Unauthorized, await MeAsync(client, before.AccessToken));
        using var rejected = await SendAsync(client, "refresh", cookie);
        Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
        var (after, _) = await LoginAsync(client);
        Assert.Equal(RoleNames.Learner, Assert.Single(after.User.Roles));
        Assert.DoesNotContain(Permissions.ContentPublish, after.User.Permissions);
    }

    [Fact]
    public async Task InactiveLoginDoesNotCreateSessionOrIncrementFailureCounter()
    {
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = Context(scope.ServiceProvider);
            var user = await context.Users.SingleAsync(user => user.Email == _email);
            user.IsActive = false;
            await context.SaveChangesAsync();
        }
        using var client = Client();
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { email = _email, password = _password });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        await using var checkScope = factory.Services.CreateAsyncScope();
        var checkContext = Context(checkScope.ServiceProvider);
        var account = await checkContext.Users.SingleAsync(user => user.Email == _email);
        Assert.Equal(0, account.AccessFailedCount);
        Assert.False(await checkContext.RefreshTokens.AnyAsync(row => row.UserId == account.Id));
    }

    [Fact]
    public async Task SuccessfulLoginResetsFailuresAndExpiredLockoutCanRecover()
    {
        using var client = Client();
        for (var index = 0; index < 4; index++)
        {
            using var failure = await client.PostAsJsonAsync("/api/auth/login", new { email = _email, password = "incorrect" });
            Assert.Equal(HttpStatusCode.Unauthorized, failure.StatusCode);
        }
        _ = await LoginAsync(client);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = Context(scope.ServiceProvider);
            var user = await context.Users.SingleAsync(user => user.Email == _email);
            Assert.Equal(0, user.AccessFailedCount);
            user.LockoutEnd = DateTimeOffset.UtcNow.AddSeconds(-5);
            await context.SaveChangesAsync();
        }
        _ = await LoginAsync(client);
    }

    [Fact]
    public async Task RefreshRequiresCookieAndIgnoresTokenInJson()
    {
        using var client = Client();
        var (auth, cookie) = await LoginAsync(client);
        using var response = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = cookie[(cookie.IndexOf('=') + 1)..] });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await MeAsync(client, auth.AccessToken));
        using var valid = await SendAsync(client, "refresh", cookie);
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
    }

    [Theory]
    [InlineData("", 403)]
    [InlineData("https://evil.example", 403)]
    [InlineData("null", 403)]
    [InlineData("https://localhost:5173.evil.example", 403)]
    public async Task CookieEndpointsRejectUntrustedOrigins(string origin, int status)
    {
        using var client = Client(origin: origin);
        foreach (var endpoint in new[] { "login", "refresh", "logout" })
        {
            using var response = endpoint == "login"
                ? await client.PostAsJsonAsync("/api/auth/login", new { email = _email, password = _password })
                : await SendAsync(client, endpoint, null);
            Assert.Equal(status, (int)response.StatusCode);
            Assert.False(response.Headers.Contains("Set-Cookie"));
            Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
        }
    }

    [Fact]
    public async Task HttpsAndExactCredentialedCorsAreRequired()
    {
        using var insecure = Client(https: false);
        using var denied = await SendAsync(insecure, "refresh", null);
        Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode);
        using var client = Client();
        using var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/auth/login");
        preflight.Headers.Add("Access-Control-Request-Method", "POST");
        preflight.Headers.Add("Access-Control-Request-Headers", "content-type");
        using var response = await client.SendAsync(preflight);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("https://localhost:5173", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Equal("true", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Credentials")));
        using var missing = await SendAsync(client, "refresh", null);
        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
    }

    [Theory]
    [InlineData("email")]
    [InlineData("password-null")]
    [InlineData("password-length")]
    public async Task InvalidLoginReturnsFieldErrorsBeforeCreatingSessions(string invalidField)
    {
        using var client = Client();
        var password = invalidField == "password-null" ? null : invalidField == "password-length" ? new string('x', 129) : _password;
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { email = invalidField == "email" ? "invalid" : _email, password });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("validation_failed", json.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("traceId").GetString()));
        Assert.True(json.RootElement.GetProperty("errors").TryGetProperty(invalidField == "email" ? "email" : "password", out _));
        await using var scope = factory.Services.CreateAsyncScope();
        var context = Context(scope.ServiceProvider);
        var user = await context.Users.SingleAsync(user => user.Email == _email);
        Assert.Equal(0, user.AccessFailedCount);
        Assert.False(await context.RefreshTokens.AnyAsync(row => row.UserId == user.Id));
    }

    [Fact]
    public async Task DuplicateOriginRejectsRefreshWithoutMutatingItsFamily()
    {
        using var client = Client();
        var (auth, cookie) = await LoginAsync(client);
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.TryAddWithoutValidation("Origin", new[] { "https://localhost:5173", "https://localhost:5173" });
        using var rejected = await SendAsync(client, "refresh", cookie);
        Assert.Equal(HttpStatusCode.Forbidden, rejected.StatusCode);
        Assert.False(rejected.Headers.Contains("Set-Cookie"));
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Add("Origin", "https://localhost:5173");
        Assert.Equal(HttpStatusCode.OK, await MeAsync(client, auth.AccessToken));
        using var accepted = await SendAsync(client, "refresh", cookie);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
    }

    [Fact]
    public async Task AuthLifecycleDoesNotWritePasswordsOrTokensToApplicationLogs()
    {
        using var logs = new CapturedLogs();
        using var captured = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<ILoggerProvider>(logs)));
        using var client = captured.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost:7041"), HandleCookies = false
        });
        client.DefaultRequestHeaders.Add("Origin", "https://localhost:5173");
        var (auth, cookie) = await LoginAsync(client);
        using var rotated = await SendAsync(client, "refresh", cookie);
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var nextAuth = (await rotated.Content.ReadFromJsonAsync<AuthResponse>())!;
        var nextCookie = Cookie(rotated);
        using var logout = await SendAsync(client, "logout", nextCookie);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        var secrets = new[] { _password, auth.AccessToken, nextAuth.AccessToken, cookie.Split('=')[1], nextCookie.Split('=')[1] };
        Assert.NotEmpty(logs.Messages);
        Assert.False(logs.Messages.Any(message => secrets.Any(secret => message.Contains(secret, StringComparison.Ordinal))),
            "Auth logs must not contain password, access token or raw refresh token values.");
    }

    private HttpClient Client(bool https = true, string origin = "https://localhost:5173")
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri(https ? "https://localhost:7041" : "http://localhost:5063"),
            AllowAutoRedirect = false, HandleCookies = false
        });
        if (origin.Length > 0) client.DefaultRequestHeaders.Add("Origin", origin);
        return client;
    }

    private async Task<(AuthResponse Auth, string Cookie)> LoginAsync(HttpClient client, string? expectedRole = null)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { email = $"  {_email.ToUpperInvariant()}  ", password = _password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cookieHeader = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.Contains("secure", cookieHeader);
        Assert.Contains("httponly", cookieHeader);
        Assert.Contains("samesite=strict", cookieHeader);
        Assert.Contains("path=/", cookieHeader);
        Assert.DoesNotContain("domain=", cookieHeader);
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(new[] { "accessToken", "expiresAt", "user" }, json.RootElement.EnumerateObject().Select(property => property.Name).Order().ToArray());
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
        if (expectedRole is not null) Assert.Contains(expectedRole, auth.User.Roles);
        return (auth, Cookie(response));
    }

    private static string Cookie(HttpResponseMessage response) => Assert.Single(response.Headers.GetValues("Set-Cookie")).Split(';')[0];
    private static string Hash(string cookie) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(cookie[(cookie.IndexOf('=') + 1)..])));
    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string endpoint, string? cookie)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/auth/{endpoint}");
        if (cookie is not null) request.Headers.Add("Cookie", cookie);
        return await client.SendAsync(request);
    }
    private static async Task<HttpStatusCode> MeAsync(HttpClient client, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }
    private static KotobaDbContext Context(IServiceProvider services)
    {
        var context = services.GetRequiredService<KotobaDbContext>();
        Assert.Equal(KotobaApiFactory.TestDatabaseName, context.Database.GetDbConnection().Database);
        return context;
    }

    private sealed class BrokenPrincipalFactory : IUserClaimsPrincipalFactory<ApplicationUser>
    {
        public Task<ClaimsPrincipal> CreateAsync(ApplicationUser user) => throw new InvalidOperationException("Simulated JWT principal failure.");
    }
}
