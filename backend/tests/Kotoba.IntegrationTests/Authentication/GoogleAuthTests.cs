using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Kotoba.Api.Authentication;
using Kotoba.Api.Configuration;
using Kotoba.Application.Authentication.Google;
using Kotoba.Application.Authentication.Interfaces;
using Kotoba.Application.Authentication.Shared;
using Kotoba.Application.Authorization;
using Kotoba.Infrastructure.Identity;
using Kotoba.Infrastructure.Persistence;
using Kotoba.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Kotoba.IntegrationTests.Authentication;

[Collection("Identity database")]
public sealed class GoogleAuthTests(GoogleProviderFixture provider) : IClassFixture<GoogleProviderFixture>, IAsyncLifetime
{
    private readonly KotobaApiFactory original = new();
    private WebApplicationFactory<Program> factory = null!;
    private readonly string email = $"Google-{Guid.NewGuid():N}@example.test";
    private readonly string password = $"google-link-passphrase-{Guid.NewGuid():N}";
    private readonly CapturedLogs logs = new();
    private readonly List<string> protocolFailures = [];

    public async Task InitializeAsync()
    {
        factory = original.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<ILoggerProvider>(logs);
            services.PostConfigure<GoogleOptions>(GoogleDefaults.AuthenticationScheme, options =>
            {
                options.AuthorizationEndpoint = "https://google-provider.test/authorize";
                options.TokenEndpoint = provider.Url + "/token";
                options.UserInformationEndpoint = provider.Url + "/userinfo";
                options.Backchannel = new HttpClient { Timeout = TimeSpan.FromMilliseconds(700) };
                var failure = options.Events.OnRemoteFailure;
                options.Events.OnRemoteFailure = async context =>
                {
                    protocolFailures.Add(context.Failure?.ToString() ?? "Unknown test-provider failure");
                    await failure(context);
                };
            });
        }));
        await using var scope = factory.Services.CreateAsyncScope();
        _ = Context(scope.ServiceProvider);
        await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync();
    }

    public async Task DisposeAsync()
    {
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = Context(scope.ServiceProvider);
            var ids = await db.Users.Where(row => row.Email == email || row.Email == "other-" + email).Select(row => row.Id).ToArrayAsync();
            await db.RefreshTokens.Where(row => ids.Contains(row.UserId)).ExecuteDeleteAsync();
            await db.Users.Where(row => ids.Contains(row.Id)).ExecuteDeleteAsync();
        }
        await factory.DisposeAsync();
        await original.DisposeAsync();
        logs.Dispose();
    }

    [Theory]
    [InlineData("ok")]
    [InlineData("v2")]
    public async Task NewGoogleUserIsLearnerHasHashedRefreshAndProviderLinkAndCanLoginAgain(string responseShape)
    {
        using var client = Client();
        var start = await StartAsync(client);
        var query = QueryHelpers.ParseQuery(new Uri(start.Url).Query);
        Assert.Equal("https://localhost:7041/signin-google", query["redirect_uri"]);
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.Equal("code", query["response_type"]);
        Assert.Equal("https://www.googleapis.com/oauth2/v3/userinfo", GoogleDefaults.UserInformationEndpoint);
        Assert.DoesNotContain("kotoba-test-secret", start.Url);
        Assert.DoesNotContain("access_token", start.Url);
        var completed = await OAuthAsync(client, start, responseShape);
        Assert.True(completed.Headers.Location!.ToString().EndsWith("status=signed_in", StringComparison.Ordinal), string.Join("\n", protocolFailures));
        Assert.Equal("https://localhost:5173", completed.Headers.Location.GetLeftPart(UriPartial.Authority));
        var refresh = Cookie(completed, "__Host-kotoba-refresh");
        var auth = await RefreshAsync(client, refresh);
        Assert.Equal(new[] { RoleNames.Learner }, auth.User.Roles);
        Assert.Contains("learning.use", auth.User.Permissions);
        Assert.DoesNotContain("users.manage", auth.User.Permissions);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = Context(scope.ServiceProvider);
            var user = await db.Users.SingleAsync(row => row.Email == email);
            Assert.Null(user.PasswordHash);
            Assert.True(user.EmailConfirmed);
            Assert.Equal(auth.User.Id, (await db.UserLogins.SingleAsync(row => row.ProviderKey == email)).UserId);
            Assert.All(await db.RefreshTokens.Where(row => row.UserId == user.Id).ToArrayAsync(), row => Assert.Equal(64, row.TokenHash.Length));
            Assert.DoesNotContain(refresh.Split('=')[1], string.Join(",", await db.UserTokens.Where(row => row.UserId == user.Id).Select(row => row.Value).ToArrayAsync()));
        }
        var again = await OAuthAsync(client, await StartAsync(client));
        var againAuth = await RefreshAsync(client, Cookie(again, "__Host-kotoba-refresh"));
        Assert.Equal(auth.User.Id, againAuth.User.Id);
        Assert.DoesNotContain(logs.Messages, line => line.Contains(auth.AccessToken, StringComparison.Ordinal) || line.Contains(refresh.Split('=')[1], StringComparison.Ordinal));
    }

    [Fact]
    public async Task MatchingEmailDoesNotMergeAndExplicitLinkInvalidatesOldSessions()
    {
        using var client = Client();
        var auth = await RegisterLoginAsync(client);
        var refused = await OAuthAsync(client, await StartAsync(client));
        Assert.EndsWith("status=account_link_required", refused.Headers.Location!.ToString());
        Assert.DoesNotContain(refused.Headers.GetValues("Set-Cookie"), row => row.StartsWith("__Host-kotoba-refresh="));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = Context(scope.ServiceProvider);
            Assert.False(await db.UserLogins.AnyAsync(row => row.UserId == auth.User.Id));
        }
        var linked = await OAuthAsync(client, await StartAsync(client, auth.AccessToken, password));
        Assert.EndsWith("status=linked", linked.Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.Unauthorized, await MeAsync(client, auth.AccessToken));
        var next = await RefreshAsync(client, Cookie(linked, "__Host-kotoba-refresh"));
        Assert.Equal(auth.User.Id, next.User.Id);
        Assert.Equal(HttpStatusCode.OK, await MeAsync(client, next.AccessToken));
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.DoesNotContain(logs.Messages, line => line.Contains(password, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("inactive")]
    [InlineData("locked")]
    [InlineData("stamp")]
    [InlineData("logout")]
    public async Task PendingLinkRechecksUserAndOriginalSession(string scenario)
    {
        using var client = Client();
        var auth = await RegisterLoginAsync(client);
        var start = await StartAsync(client, auth.AccessToken, password);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = Context(scope.ServiceProvider);
            var user = await db.Users.SingleAsync(row => row.Id == auth.User.Id);
            switch (scenario)
            {
                case "inactive": user.IsActive = false; break;
                case "locked": user.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(5); break;
                case "stamp": user.SecurityStamp = Guid.NewGuid().ToString(); break;
                case "logout": await db.RefreshTokens.Where(row => row.UserId == user.Id).ExecuteDeleteAsync(); break;
            }
            await db.SaveChangesAsync();
        }
        var result = await OAuthAsync(client, start);
        Assert.EndsWith("status=invalid_account", result.Headers.Location!.ToString());
        await using var check = factory.Services.CreateAsyncScope();
        Assert.False(await Context(check.ServiceProvider).UserLogins.AnyAsync(row => row.UserId == auth.User.Id));
    }

    [Theory]
    [InlineData("token500")]
    [InlineData("token-malformed")]
    [InlineData("userinfo500")]
    [InlineData("userinfo-malformed")]
    [InlineData("timeout")]
    [InlineData("unverified")]
    [InlineData("missing-subject")]
    [InlineData("missing-verification")]
    [InlineData("string-verification")]
    [InlineData("conflicting-verification")]
    public async Task ProviderFailureNeverCreatesAccountOrSession(string scenario)
    {
        using var client = Client();
        var result = await OAuthAsync(client, await StartAsync(client), scenario);
        Assert.EndsWith(scenario is "unverified" or "missing-subject" or "missing-verification" or "string-verification" or "conflicting-verification"
            ? "status=invalid_google_identity" : "status=oauth_failed", result.Headers.Location!.ToString());
        await using var scope = factory.Services.CreateAsyncScope();
        Assert.False(await Context(scope.ServiceProvider).Users.AnyAsync(row => row.Email == email));
    }

    [Theory]
    [InlineData("state")]
    [InlineData("correlation")]
    [InlineData("denied")]
    [InlineData("pkce")]
    public async Task InvalidOAuthProtocolIsRejectedBeforePersistence(string scenario)
    {
        using var client = Client();
        var result = await OAuthAsync(client, await StartAsync(client), scenario);
        Assert.EndsWith("status=oauth_failed", result.Headers.Location!.ToString());
        await using var scope = factory.Services.CreateAsyncScope();
        Assert.False(await Context(scope.ServiceProvider).Users.AnyAsync(row => row.Email == email));
    }

    [Fact]
    public async Task CompletionTicketIsSingleUseAndExternalCookieDoesNotAuthenticateApi()
    {
        using var client = Client();
        var ticket = await TicketAsync(client, await StartAsync(client));
        using var meRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        meRequest.Headers.Add("Cookie", ticket);
        using var me = await client.SendAsync(meRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
        using var first = await CompleteAsync(client, ticket);
        using var replay = await CompleteAsync(client, ticket);
        Assert.EndsWith("status=signed_in", first.Headers.Location!.ToString());
        Assert.EndsWith("status=invalid_external", replay.Headers.Location!.ToString());
        await using var scope = factory.Services.CreateAsyncScope();
        var db = Context(scope.ServiceProvider);
        var id = await db.Users.Where(row => row.Email == email).Select(row => row.Id).SingleAsync();
        Assert.Equal(1, await db.RefreshTokens.CountAsync(row => row.UserId == id));
    }

    [Fact]
    public async Task LinkCannotStealGoogleIdentityOwnedByAnotherAccount()
    {
        using var client = Client();
        using var google = await OAuthAsync(client, await StartAsync(client));
        var account = await RegisterLoginAsync(client, "other-" + email);
        using var conflict = await OAuthAsync(client, await StartAsync(client, account.AccessToken, password));
        Assert.EndsWith("status=link_conflict", conflict.Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.OK, await MeAsync(client, account.AccessToken));
    }

    [Fact]
    public async Task LinkRequiresBearerAndPasswordAndHonorsLockout()
    {
        using var client = Client();
        using var anonymous = await client.PostAsJsonAsync("/api/auth/google/link/start", new { password });
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        var auth = await RegisterLoginAsync(client);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/google/link/start") { Content = JsonContent.Create(new { password = "incorrect" }) };
            request.Headers.Authorization = new("Bearer", auth.AccessToken);
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, await MeAsync(client, auth.AccessToken));
        await using var scope = factory.Services.CreateAsyncScope();
        Assert.True((await Context(scope.ServiceProvider).Users.SingleAsync(row => row.Id == auth.User.Id)).LockoutEnd > DateTimeOffset.UtcNow);
    }

    [Theory]
    [InlineData("http://localhost:5063", "https://localhost:5173", 400)]
    [InlineData("https://localhost:7041", "", 403)]
    [InlineData("https://localhost:7041", "https://evil.test", 403)]
    public async Task StartRequiresHttpsAndExactOrigin(string address, string origin, int expected)
    {
        using var client = Client(address, origin);
        using var response = await client.PostAsync("/api/auth/google/start", null);
        Assert.Equal(expected, (int)response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task IssuerFailureRollsBackNewUserLinkAndRefresh()
    {
        await using var broken = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Replace(ServiceDescriptor.Scoped<Microsoft.AspNetCore.Identity.IUserClaimsPrincipalFactory<ApplicationUser>, BrokenPrincipalFactory>())));
        using var client = broken.CreateClient(new() { BaseAddress = new Uri("https://localhost:7041"), AllowAutoRedirect = false, HandleCookies = false });
        client.DefaultRequestHeaders.Add("Origin", "https://localhost:5173");
        using var result = await OAuthAsync(client, await StartAsync(client));
        Assert.Equal(HttpStatusCode.InternalServerError, result.StatusCode);
        Assert.DoesNotContain(result.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies : [], row => row.StartsWith("__Host-kotoba-refresh="));
        await using var scope = factory.Services.CreateAsyncScope();
        Assert.False(await Context(scope.ServiceProvider).Users.AnyAsync(row => row.Email == email));
    }

    private sealed class BrokenPrincipalFactory : Microsoft.AspNetCore.Identity.IUserClaimsPrincipalFactory<ApplicationUser>
    {
        public Task<ClaimsPrincipal> CreateAsync(ApplicationUser user) => throw new InvalidOperationException("Synthetic issuer failure.");
    }

    [Fact]
    public async Task ConcurrentFirstSignInsCreateOneUserAndOneProviderLink()
    {
        async Task<GoogleLoginResult> CompleteInOwnScopeAsync()
        {
            await using var scope = factory.Services.CreateAsyncScope();
            _ = Context(scope.ServiceProvider);
            return await scope.ServiceProvider.GetRequiredService<IGoogleAuthentication>().CompleteAsync(new(email, email, "Concurrent learner", true));
        }
        var results = await Task.WhenAll(CompleteInOwnScopeAsync(), CompleteInOwnScopeAsync());
        Assert.All(results, result => Assert.Equal(GoogleLoginStatus.SignedIn, result.Status));
        Assert.Equal(results[0].Session!.Response!.User.Id, results[1].Session!.Response!.User.Id);
        await using var check = factory.Services.CreateAsyncScope();
        var db = Context(check.ServiceProvider);
        Assert.Equal(1, await db.Users.CountAsync(row => row.Email == email));
        Assert.Equal(1, await db.UserLogins.CountAsync(row => row.ProviderKey == email));
    }

    [Fact]
    public async Task LinkIssuerFailureRollsBackStampRevocationAndProviderLink()
    {
        using var client = Client();
        var auth = await RegisterLoginAsync(client);
        GoogleLinkContext account;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = Context(scope.ServiceProvider);
            var user = await db.Users.SingleAsync(row => row.Id == auth.User.Id);
            var family = await db.RefreshTokens.Where(row => row.UserId == user.Id).Select(row => row.FamilyId).SingleAsync();
            account = new(user.Id, family, user.SecurityStamp!);
        }
        await using var broken = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Replace(ServiceDescriptor.Scoped<Microsoft.AspNetCore.Identity.IUserClaimsPrincipalFactory<ApplicationUser>, BrokenPrincipalFactory>())));
        await using (var scope = broken.Services.CreateAsyncScope())
        {
            _ = Context(scope.ServiceProvider);
            await Assert.ThrowsAsync<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<IGoogleAuthentication>()
                .CompleteAsync(new(email, email, "Link learner", true), account));
        }
        await using var check = factory.Services.CreateAsyncScope();
        var checkDb = Context(check.ServiceProvider);
        Assert.Equal(account.SecurityStamp, (await checkDb.Users.SingleAsync(row => row.Id == auth.User.Id)).SecurityStamp);
        Assert.False(await checkDb.UserLogins.AnyAsync(row => row.UserId == auth.User.Id));
        Assert.False(await checkDb.RefreshTokens.AnyAsync(row => row.UserId == auth.User.Id && row.RevokedAt != null));
        Assert.Equal(HttpStatusCode.OK, await MeAsync(client, auth.AccessToken));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GoogleLoginRejectsInactiveOrLockedExistingUser(bool locked)
    {
        using var client = Client();
        using var first = await OAuthAsync(client, await StartAsync(client));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = Context(scope.ServiceProvider);
            var user = await db.Users.SingleAsync(row => row.Email == email);
            if (locked) user.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(5);
            else user.IsActive = false;
            await db.SaveChangesAsync();
        }
        using var second = await OAuthAsync(client, await StartAsync(client));
        Assert.EndsWith("status=invalid_account", second.Headers.Location!.ToString());
    }

    [Fact]
    public async Task ProviderKeyRemainsAuthoritativeWhenGoogleEmailChanges()
    {
        using var client = Client();
        var local = await RegisterLoginAsync(client, "other-" + email);
        using var first = await OAuthAsync(client, await StartAsync(client));
        var google = await RefreshAsync(client, Cookie(first, "__Host-kotoba-refresh"));
        await using var scope = factory.Services.CreateAsyncScope();
        _ = Context(scope.ServiceProvider);
        var result = await scope.ServiceProvider.GetRequiredService<IGoogleAuthentication>().CompleteAsync(new(email, "other-" + email, "Changed name", true));
        Assert.Equal(GoogleLoginStatus.SignedIn, result.Status);
        Assert.Equal(google.User.Id, result.Session!.Response!.User.Id);
        Assert.NotEqual(local.User.Id, result.Session.Response.User.Id);
    }

    private HttpClient Client(string address = "https://localhost:7041", string origin = "https://localhost:5173")
    {
        var client = factory.CreateClient(new() { BaseAddress = new Uri(address), AllowAutoRedirect = false, HandleCookies = false });
        if (origin.Length > 0) client.DefaultRequestHeaders.Add("Origin", origin);
        return client;
    }

    private async Task<(string Url, string Correlation)> StartAsync(HttpClient client, string? bearer = null, string? linkPassword = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, bearer is null ? "/api/auth/google/start" : "/api/auth/google/link/start");
        if (bearer is not null) { request.Headers.Authorization = new("Bearer", bearer); request.Content = JsonContent.Create(new { password = linkPassword }); }
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var correlation = response.Headers.GetValues("Set-Cookie").Single(row => row.StartsWith(".AspNetCore.Correlation.", StringComparison.Ordinal));
        Assert.Contains("secure", correlation);
        Assert.Contains("httponly", correlation);
        return (body.GetProperty("authorizationUrl").GetString()!, correlation.Split(';')[0]);
    }

    private async Task<HttpResponseMessage> OAuthAsync(HttpClient client, (string Url, string Correlation) start, string scenario = "ok")
    {
        var ticketOrFailure = await ProviderCallbackAsync(client, start, scenario);
        if (ticketOrFailure.Headers.Location?.ToString() != "/api/auth/google/callback") return ticketOrFailure;
        var ticket = Cookie(ticketOrFailure, "__Host-kotoba-external");
        ticketOrFailure.Dispose();
        return await CompleteAsync(client, ticket);
    }

    private async Task<string> TicketAsync(HttpClient client, (string Url, string Correlation) start)
    {
        using var response = await ProviderCallbackAsync(client, start, "ok");
        Assert.Equal("/api/auth/google/callback", response.Headers.Location!.ToString());
        return Cookie(response, "__Host-kotoba-external");
    }

    private async Task<HttpResponseMessage> ProviderCallbackAsync(HttpClient client, (string Url, string Correlation) start, string scenario)
    {
        var query = QueryHelpers.ParseQuery(new Uri(start.Url).Query);
        var payload = JsonSerializer.Serialize(new { subject = scenario == "missing-subject" ? "" : email, email, name = "Google learner", verified = scenario != "unverified",
            scenario, challenge = scenario == "pkce" ? "wrong" : query["code_challenge"].ToString(), redirectUri = query["redirect_uri"].ToString() });
        var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(payload));
        var path = QueryHelpers.AddQueryString("/signin-google", new Dictionary<string, string?>
        { ["state"] = scenario == "state" ? "tampered" : query["state"].ToString(), ["code"] = code, ["error"] = scenario == "denied" ? "access_denied" : null });
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (scenario != "correlation") request.Headers.Add("Cookie", start.Correlation);
        var response = await client.SendAsync(request);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
        return response;
    }

    private static Task<HttpResponseMessage> CompleteAsync(HttpClient client, string ticket)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/google/callback");
        request.Headers.Add("Cookie", ticket);
        return client.SendAsync(request);
    }

    private async Task<AuthResponse> RegisterLoginAsync(HttpClient client, string? userEmail = null)
    {
        using var register = await client.PostAsJsonAsync("/api/auth/register", new { email = userEmail ?? email, password, displayName = "Local learner" });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email = userEmail ?? email, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        return (await login.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    private static async Task<AuthResponse> RefreshAsync(HttpClient client, string cookie)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        request.Headers.Add("Cookie", cookie);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    private static async Task<HttpStatusCode> MeAsync(HttpClient client, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    private static string Cookie(HttpResponseMessage response, string name) =>
        response.Headers.GetValues("Set-Cookie").Single(row => row.StartsWith(name + "=", StringComparison.Ordinal) && !row.Contains("expires=Thu, 01 Jan 1970", StringComparison.Ordinal)).Split(';')[0];

    private static KotobaDbContext Context(IServiceProvider services)
    {
        var db = services.GetRequiredService<KotobaDbContext>();
        Assert.Equal(KotobaApiFactory.TestDatabaseName, db.Database.GetDbConnection().Database);
        return db;
    }
}
