using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Data.Common;
using Kotoba.Application.Accounts.Admin;
using Kotoba.Application.Authentication.Shared;
using Kotoba.Application.Authorization;
using Kotoba.Infrastructure.Identity;
using Kotoba.Infrastructure.Persistence;
using Kotoba.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Kotoba.IntegrationTests.Authentication;

[Collection("Identity database")]
public sealed class AdminAccountTests(KotobaApiFactory factory) : IClassFixture<KotobaApiFactory>, IAsyncLifetime
{
    private readonly string suffix = Guid.NewGuid().ToString("N");
    private readonly string password = $"admin-test-passphrase-{Guid.NewGuid():N}";
    private readonly List<Guid> created = [];
    private Guid admin;
    private Guid learner;
    private Guid moderator;

    public async Task InitializeAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        _ = Context(scope.ServiceProvider);
        await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync();
        admin = await CreateAsync("admin", RoleNames.Admin);
        learner = await CreateAsync("learner", RoleNames.Learner);
        moderator = await CreateAsync("moderator", RoleNames.Moderator);
    }
    public async Task DisposeAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = Context(scope.ServiceProvider);
        await db.RefreshTokens.Where(row => created.Contains(row.UserId)).ExecuteDeleteAsync();
        await db.Users.Where(row => created.Contains(row.Id)).ExecuteDeleteAsync();
    }

    [Theory]
    [InlineData("anonymous")]
    [InlineData("learner")]
    [InlineData("moderator")]
    public async Task OnlyAdminCanListOrMutateAccounts(string role)
    {
        using var client = Client();
        var token = role == "anonymous" ? null : (await LoginAsync(client, role)).Auth.AccessToken;
        foreach (var endpoint in new[] { "", $"/{learner}/roles", $"/{learner}/status" })
        {
            using var result = await SendAsync(client, token, endpoint, endpoint.Length == 0 ? null : new { roles = new[] { "Admin" }, isActive = false, version = "ignored" });
            Assert.Equal(role == "anonymous" ? HttpStatusCode.Unauthorized : HttpStatusCode.Forbidden, result.StatusCode);
            Assert.True(result.Headers.CacheControl?.NoStore);
        }
    }

    [Fact]
    public async Task ListingIsPagedFilteredAndExcludesSecretsAndPersonalLearningData()
    {
        using var client = Client();
        var (auth, _) = await LoginAsync(client, "admin");
        using var response = await SendAsync(client, auth.AccessToken, $"?query={suffix}&pageSize=2&page=1");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = (await response.Content.ReadFromJsonAsync<AccountPage>())!;
        Assert.Equal(3, page.Total);
        Assert.Equal(2, page.Items.Length);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(new[] { "createdAt", "displayName", "email", "id", "isActive", "lockoutEnd", "roles", "updatedAt", "version" },
            json.RootElement.GetProperty("items")[0].EnumerateObject().Select(property => property.Name).Order().ToArray());
        using var second = await SendAsync(client, auth.AccessToken, $"?query={suffix}&pageSize=2&page=2");
        var next = (await second.Content.ReadFromJsonAsync<AccountPage>())!;
        Assert.Single(next.Items);
        Assert.DoesNotContain(next.Items[0].Id, page.Items.Select(row => row.Id));
        using var me = new HttpRequestMessage(HttpMethod.Get, $"/api/auth/me?userId={learner}");
        me.Headers.Authorization = new("Bearer", auth.AccessToken);
        using var own = await client.SendAsync(me);
        Assert.Equal(admin, (await own.Content.ReadFromJsonAsync<AuthUserResponse>())!.Id);
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?page=100001")]
    [InlineData("?pageSize=101")]
    [InlineData("?pageSize=-1")]
    public async Task RejectsUnboundedPagination(string query)
    {
        using var client = Client();
        var (auth, _) = await LoginAsync(client, "admin");
        using var response = await SendAsync(client, auth.AccessToken, query);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("unknown")]
    [InlineData("duplicate")]
    [InlineData("missing-version")]
    public async Task ValidatesRoleSetAndVersion(string scenario)
    {
        using var client = Client();
        var (auth, _) = await LoginAsync(client, "admin");
        var target = await AccountAsync(client, auth.AccessToken, learner);
        var set = scenario switch { "empty" => Array.Empty<string>(), "unknown" => ["Owner"], "duplicate" => ["Admin", "Admin"], _ => new[] { "Admin" } };
        using var response = await SendAsync(client, auth.AccessToken, $"/{learner}/roles", new { roles = set, version = scenario == "missing-version" ? null : target.Version });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(target.Version, (await AccountAsync(client, auth.AccessToken, learner)).Version);
    }

    [Fact]
    public async Task RoleChangeRevokesAllFamiliesAndOldJwtButNewLoginHasNewPermissions()
    {
        using var client = Client();
        var (auth, _) = await LoginAsync(client, "admin");
        var first = await LoginAsync(client, "learner");
        var second = await LoginAsync(client, "learner");
        var target = await AccountAsync(client, auth.AccessToken, learner);
        using var response = await SendAsync(client, auth.AccessToken, $"/{learner}/roles", new { roles = new[] { "Learner", "Moderator" }, version = target.Version });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var changed = (await response.Content.ReadFromJsonAsync<ManagedAccount>())!;
        Assert.NotEqual(target.Version, changed.Version);
        foreach (var old in new[] { first, second })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(client, old.Auth.AccessToken));
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
            request.Headers.Add("Cookie", old.Cookie);
            using var refresh = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        }
        var current = await LoginAsync(client, "learner");
        Assert.Contains(Permissions.ContentPublish, current.Auth.User.Permissions);
        Assert.DoesNotContain(Permissions.UsersManage, current.Auth.User.Permissions);
    }

    [Fact]
    public async Task DisableAndEnableDoesNotRestoreOldSessionsAndResetsTemporaryLockout()
    {
        using var client = Client();
        var (auth, _) = await LoginAsync(client, "admin");
        var old = await LoginAsync(client, "learner");
        var target = await AccountAsync(client, auth.AccessToken, learner);
        using var disabled = await SendAsync(client, auth.AccessToken, $"/{learner}/status", new { isActive = false, version = target.Version });
        Assert.Equal(HttpStatusCode.OK, disabled.StatusCode);
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email = Email("learner"), password });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        await using (var scope = factory.Services.CreateAsyncScope())
            await Context(scope.ServiceProvider).Users.Where(user => user.Id == learner).ExecuteUpdateAsync(setters => setters
                .SetProperty(user => user.LockoutEnd, DateTimeOffset.UtcNow.AddMinutes(5)).SetProperty(user => user.AccessFailedCount, 4));
        var version = (await disabled.Content.ReadFromJsonAsync<ManagedAccount>())!.Version;
        using var enabled = await SendAsync(client, auth.AccessToken, $"/{learner}/status", new { isActive = true, version });
        Assert.Equal(HttpStatusCode.OK, enabled.StatusCode);
        Assert.Null((await enabled.Content.ReadFromJsonAsync<ManagedAccount>())!.LockoutEnd);
        Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(client, old.Auth.AccessToken));
        _ = await LoginAsync(client, "learner");
        await using var check = factory.Services.CreateAsyncScope();
        Assert.Equal(0, (await Context(check.ServiceProvider).Users.FindAsync(learner))!.AccessFailedCount);
    }

    [Theory]
    [InlineData("roles")]
    [InlineData("status")]
    public async Task CannotRemoveLastAvailableAdmin(string mode)
    {
        using var client = Client();
        var (auth, _) = await LoginAsync(client, "admin");
        var target = await AccountAsync(client, auth.AccessToken, admin);
        using var response = await SendAsync(client, auth.AccessToken, $"/{admin}/{mode}", mode == "roles"
            ? new { roles = new[] { "Learner" }, version = target.Version } : (object)new { isActive = false, version = target.Version });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("users.last_admin", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(client, auth.AccessToken));
    }

    [Fact]
    public async Task ConcurrentSelfDemotionsPreserveOneAdmin()
    {
        var other = await CreateAsync("other", RoleNames.Admin);
        using var client = Client();
        var (first, _) = await LoginAsync(client, "admin");
        var (second, _) = await LoginAsync(client, "other");
        var a = await AccountAsync(client, first.AccessToken, admin);
        var b = await AccountAsync(client, first.AccessToken, other);
        var responses = await Task.WhenAll(SendAsync(client, first.AccessToken, $"/{admin}/roles", new { roles = new[] { "Learner" }, version = a.Version }),
            SendAsync(client, second.AccessToken, $"/{other}/roles", new { roles = new[] { "Learner" }, version = b.Version }));
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        foreach (var response in responses) response.Dispose();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = Context(scope.ServiceProvider);
        Assert.Equal(1, await (from member in db.UserRoles join role in db.Roles on member.RoleId equals role.Id
                               where created.Contains(member.UserId) && role.Name == RoleNames.Admin select member).CountAsync());
    }

    [Fact]
    public async Task ConcurrentEditsUseVersionAndNoOpDoesNotRevokeSession()
    {
        using var client = Client();
        var (auth, _) = await LoginAsync(client, "admin");
        var old = await LoginAsync(client, "learner");
        var target = await AccountAsync(client, auth.AccessToken, learner);
        using var noop = await SendAsync(client, auth.AccessToken, $"/{learner}/roles", new { roles = new[] { "Learner" }, version = target.Version });
        Assert.Equal(HttpStatusCode.OK, noop.StatusCode);
        Assert.Equal(target.Version, (await noop.Content.ReadFromJsonAsync<ManagedAccount>())!.Version);
        Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(client, old.Auth.AccessToken));
        var responses = await Task.WhenAll(SendAsync(client, auth.AccessToken, $"/{learner}/roles", new { roles = new[] { "Moderator" }, version = target.Version }),
            SendAsync(client, auth.AccessToken, $"/{learner}/status", new { isActive = false, version = target.Version }));
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        foreach (var response in responses) response.Dispose();
    }

    [Fact]
    public async Task MutationRechecksLoggedOutActorAfterWaitingForAdministrationLock()
    {
        using var client = Client();
        var (auth, cookie) = await LoginAsync(client, "admin");
        var target = await AccountAsync(client, auth.AccessToken, learner);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = Context(scope.ServiceProvider);
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(126349009, 8)");
        var pending = SendAsync(client, auth.AccessToken, $"/{learner}/roles", new { roles = new[] { "Admin" }, version = target.Version });
        var waiting = false;
        for (var attempt = 0; attempt < 100; attempt++)
        {
            waiting = await db.Database.SqlQueryRaw<bool>("SELECT EXISTS(SELECT 1 FROM pg_locks WHERE locktype='advisory' AND classid=126349009 AND objid=8 AND NOT granted) AS \"Value\"").SingleAsync();
            if (waiting) break;
            await Task.Delay(30);
        }
        Assert.True(waiting, "Mutation must have passed JWT validation and be waiting on the transaction lock.");
        using var logout = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        logout.Headers.Add("Cookie", cookie);
        using var loggedOut = await client.SendAsync(logout);
        Assert.Equal(HttpStatusCode.NoContent, loggedOut.StatusCode);
        await transaction.CommitAsync();
        using var result = await pending;
        Assert.Equal(HttpStatusCode.Unauthorized, result.StatusCode);
    }

    [Fact]
    public async Task MutationsRequireOriginAndMissingTargetOrBooleanAreHandled()
    {
        using var client = Client();
        var (auth, _) = await LoginAsync(client, "admin");
        var target = await AccountAsync(client, auth.AccessToken, learner);
        client.DefaultRequestHeaders.Remove("Origin");
        using var denied = await SendAsync(client, auth.AccessToken, $"/{learner}/roles", new { roles = new[] { "Admin" }, version = target.Version });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        client.DefaultRequestHeaders.Add("Origin", "https://localhost:5173");
        using var missing = await SendAsync(client, auth.AccessToken, $"/{Guid.NewGuid()}/status", new { isActive = true, version = target.Version });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var boolean = await SendAsync(client, auth.AccessToken, $"/{learner}/status", new { version = target.Version });
        Assert.Equal(HttpStatusCode.BadRequest, boolean.StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InactiveOrTemporarilyLockedAdminDoesNotCountAsAvailable(bool temporary)
    {
        var other = await CreateAsync("unavailable", RoleNames.Admin);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = Context(scope.ServiceProvider);
            if (temporary) await db.Users.Where(user => user.Id == other).ExecuteUpdateAsync(setters => setters.SetProperty(user => user.LockoutEnd, DateTimeOffset.UtcNow.AddMinutes(10)));
            else await db.Users.Where(user => user.Id == other).ExecuteUpdateAsync(setters => setters.SetProperty(user => user.IsActive, false));
        }
        using var client = Client();
        var (auth, _) = await LoginAsync(client, "admin");
        var target = await AccountAsync(client, auth.AccessToken, admin);
        using var result = await SendAsync(client, auth.AccessToken, $"/{admin}/status", new { isActive = false, version = target.Version });
        Assert.Equal(HttpStatusCode.Conflict, result.StatusCode);
        Assert.Equal("users.last_admin", (await result.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task FailureAfterRoleAndStampUpdatesRollsBackMembershipAndAllSessions()
    {
        using var original = Client();
        var (old, _) = await LoginAsync(original, "learner");
        await using var fault = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddDbContext<KotobaDbContext>(options => options.AddInterceptors(new FailSessionRevocation()))));
        using var client = fault.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new("https://localhost:7041"), HandleCookies = false });
        client.DefaultRequestHeaders.Add("Origin", "https://localhost:5173");
        var (auth, _) = await LoginAsync(client, "admin");
        var target = await AccountAsync(client, auth.AccessToken, learner);
        using var response = await SendAsync(client, auth.AccessToken, $"/{learner}/roles", new { roles = new[] { "Admin" }, version = target.Version });
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.DoesNotContain("Simulated", await response.Content.ReadAsStringAsync());
        var after = await AccountAsync(client, auth.AccessToken, learner);
        Assert.Equal(target.Version, after.Version);
        Assert.Equal(target.Roles, after.Roles);
        Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(original, old.AccessToken));
    }

    private sealed class FailSessionRevocation : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("UPDATE refresh_tokens", StringComparison.Ordinal))
                throw new InvalidOperationException("Simulated failure after membership and stamp updates.");
            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private string Email(string name) => $"K08-{name}-{suffix}@example.test";
    private async Task<Guid> CreateAsync(string name, string role)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        _ = Context(scope.ServiceProvider);
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { Email = Email(name), UserName = Email(name), DisplayName = $"KOT-08 {name}" };
        Assert.True((await manager.CreateAsync(user, password)).Succeeded);
        created.Add(user.Id);
        Assert.True((await manager.AddToRoleAsync(user, role)).Succeeded);
        return user.Id;
    }
    private HttpClient Client()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new("https://localhost:7041"), HandleCookies = false });
        client.DefaultRequestHeaders.Add("Origin", "https://localhost:5173");
        return client;
    }
    private async Task<(AuthResponse Auth, string Cookie)> LoginAsync(HttpClient client, string name)
    {
        using var result = await client.PostAsJsonAsync("/api/auth/login", new { email = Email(name), password });
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        return ((await result.Content.ReadFromJsonAsync<AuthResponse>())!, Assert.Single(result.Headers.GetValues("Set-Cookie")).Split(';')[0]);
    }
    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string? token, string endpoint, object? body = null)
    {
        using var request = new HttpRequestMessage(body is null ? HttpMethod.Get : HttpMethod.Post, "/api/admin/users" + endpoint);
        if (token is not null) request.Headers.Authorization = new("Bearer", token);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }
    private async Task<ManagedAccount> AccountAsync(HttpClient client, string token, Guid id)
    {
        using var response = await SendAsync(client, token, $"?query={suffix}&pageSize=100");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AccountPage>())!.Items.Single(row => row.Id == id);
    }
    private static async Task<HttpStatusCode> MeStatusAsync(HttpClient client, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Authorization = new("Bearer", token);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }
    private static KotobaDbContext Context(IServiceProvider services)
    {
        var db = services.GetRequiredService<KotobaDbContext>();
        Assert.Equal(KotobaApiFactory.TestDatabaseName, db.Database.GetDbConnection().Database);
        return db;
    }
}
