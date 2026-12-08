using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Kotoba.Application.Authentication.Shared;
using Kotoba.Application.Authorization;
using Kotoba.Infrastructure.Identity;
using Kotoba.Infrastructure.Persistence;
using Kotoba.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kotoba.IntegrationTests.Authentication;

[Collection("Identity database")]
public class AuthRegisterTests : IClassFixture<KotobaApiFactory>
{
    private readonly KotobaApiFactory _factory;

    public AuthRegisterTests(KotobaApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task RegistersLearnerWithoutSigningInAndRejectsDuplicateEmail()
    {
        await SeedIdentityAsync();

        var email = $"Http-{Guid.NewGuid():N}@Example.test";
        var password = $"  Aa1!{Guid.NewGuid():N}  ";
        var otherPassword = $"Bb2!{Guid.NewGuid():N}";

        try
        {
            using var client = _factory.CreateClient(
                new WebApplicationFactoryClientOptions
                {
                    AllowAutoRedirect = false
                });

            using var created = await client.PostAsJsonAsync(
                "/api/auth/register",
                new
                {
                    email = $"  {email}  ",
                    password,
                    displayName = "  Học viên HTTP  ",
                    roles = new[] { RoleNames.Admin },
                    permissions = new[] { Permissions.UsersManage }
                });

            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            Assert.Equal(
                "application/json",
                created.Content.Headers.ContentType?.MediaType);

            Assert.Null(created.Headers.Location);
            Assert.False(created.Headers.Contains("Set-Cookie"));

            var body = await created.Content
                .ReadFromJsonAsync<AuthUserResponse>();

            Assert.NotNull(body);
            Assert.Equal(email, body.Email);
            Assert.Equal("Học viên HTTP", body.DisplayName);
            Assert.Equal(RoleNames.Learner, Assert.Single(body.Roles));

            Assert.Equal(
                new[] { Permissions.AiUse, Permissions.LearningUse },
                body.Permissions
                    .OrderBy(permission => permission, StringComparer.Ordinal)
                    .ToArray());

            using var createdJson = JsonDocument.Parse(
                await created.Content.ReadAsStringAsync());

            Assert.Equal(
                new[] { "displayName", "email", "id", "permissions", "roles" },
                createdJson.RootElement
                    .EnumerateObject()
                    .Select(property => property.Name)
                    .OrderBy(name => name, StringComparer.Ordinal)
                    .ToArray());

            using var me = await client.GetAsync("/api/auth/me");

            Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);

            using var duplicate = await client.PostAsJsonAsync(
                "/api/auth/register",
                new
                {
                    email = email.ToLowerInvariant(),
                    password = otherPassword,
                    displayName = "Changed user"
                });

            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
            Assert.Equal(
                "application/problem+json",
                duplicate.Content.Headers.ContentType?.MediaType);

            using var problem = JsonDocument.Parse(
                await duplicate.Content.ReadAsStringAsync());

            Assert.Equal(409, problem.RootElement.GetProperty("status").GetInt32());
            Assert.Equal(
                "auth.email_in_use",
                problem.RootElement.GetProperty("code").GetString());

            Assert.False(string.IsNullOrWhiteSpace(
                problem.RootElement.GetProperty("traceId").GetString()));

            await using var scope = _factory.Services.CreateAsyncScope();

            var services = scope.ServiceProvider;
            var context = GetTestContext(services);
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
            var normalizedEmail = userManager.NormalizeEmail(email);

            var user = await context.Users
                .AsNoTracking()
                .SingleAsync(x => x.NormalizedEmail == normalizedEmail);

            Assert.Equal(body.Id, user.Id);
            Assert.Equal(email, user.Email);
            Assert.Equal("Học viên HTTP", user.DisplayName);

            Assert.True(await userManager.CheckPasswordAsync(user, password));
            Assert.False(await userManager.CheckPasswordAsync(user, otherPassword));

            Assert.Equal(
                RoleNames.Learner,
                Assert.Single(await userManager.GetRolesAsync(user)));

            Assert.False(await context.RefreshTokens
                .AnyAsync(x => x.UserId == user.Id));
        }
        finally
        {
            await CleanupAsync(email);
        }
    }

    [Theory]
    [InlineData("email")]
    [InlineData("password")]
    [InlineData("displayName")]
    public async Task ReturnsValidationProblemWithoutPersistingUser(string field)
    {
        await SeedIdentityAsync();

        var email = field == "email"
            ? $"Invalid-{Guid.NewGuid():N}"
            : $"Http-{Guid.NewGuid():N}@example.test";

        try
        {
            using var client = _factory.CreateClient(
                new WebApplicationFactoryClientOptions
                {
                    AllowAutoRedirect = false
                });

            using var response = await client.PostAsJsonAsync(
                "/api/auth/register",
                new
                {
                    email,
                    password = field == "password"
                        ? "short"
                        : $"Aa1!{Guid.NewGuid():N}",
                    displayName = field == "displayName"
                        ? "   "
                        : "Validation test"
                });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(
                "application/problem+json",
                response.Content.Headers.ContentType?.MediaType);

            using var problem = JsonDocument.Parse(
                await response.Content.ReadAsStringAsync());

            var root = problem.RootElement;

            Assert.Equal(400, root.GetProperty("status").GetInt32());
            Assert.Equal(
                "validation_failed",
                root.GetProperty("code").GetString());

            Assert.False(string.IsNullOrWhiteSpace(
                root.GetProperty("traceId").GetString()));

            var errors = root.GetProperty("errors");

            Assert.Equal(
                new[] { field },
                errors.EnumerateObject()
                    .Select(property => property.Name)
                    .ToArray());

            Assert.True(errors.GetProperty(field).GetArrayLength() > 0);

            await using var scope = _factory.Services.CreateAsyncScope();

            var services = scope.ServiceProvider;
            var context = GetTestContext(services);
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
            var normalizedEmail = userManager.NormalizeEmail(email);

            Assert.False(await context.Users
                .AnyAsync(x => x.NormalizedEmail == normalizedEmail));
        }
        finally
        {
            await CleanupAsync(email);
        }
    }

    private async Task SeedIdentityAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        _ = GetTestContext(scope.ServiceProvider);

        await scope.ServiceProvider
            .GetRequiredService<IdentitySeeder>()
            .SeedAsync();
    }

    private async Task CleanupAsync(string email)
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        var services = scope.ServiceProvider;
        var context = GetTestContext(services);
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var normalizedEmail = userManager.NormalizeEmail(email);

        var userIds = await context.Users
            .Where(x => x.NormalizedEmail == normalizedEmail)
            .Select(x => x.Id)
            .ToArrayAsync();

        await context.RefreshTokens
            .Where(x => userIds.Contains(x.UserId))
            .ExecuteDeleteAsync();

        await context.Users
            .Where(x => userIds.Contains(x.Id))
            .ExecuteDeleteAsync();
    }

    private static KotobaDbContext GetTestContext(IServiceProvider services)
    {
        var context = services.GetRequiredService<KotobaDbContext>();

        Assert.Equal(
            KotobaApiFactory.TestDatabaseName,
            context.Database.GetDbConnection().Database);

        return context;
    }
}