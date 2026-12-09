using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Kotoba.Application.Authentication.Shared;
using Kotoba.Infrastructure.Identity;
using Kotoba.Infrastructure.Persistence;
using Kotoba.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kotoba.IntegrationTests.Authentication;

[Collection("Identity database")]
public sealed class ControllerBindingTests(KotobaApiFactory factory) : IClassFixture<KotobaApiFactory>
{
    [Theory]
    [InlineData("[]")]
    [InlineData("true")]
    [InlineData("\"private-body-marker\"")]
    [InlineData("{\"email\":42,\"password\":\"private-body-marker\"}")]
    [InlineData("{\"displayName\":{\"raw\":\"private-body-marker\"}}")]
    public async Task ControllerRejectsWrongJsonShapesWithoutExposingFormatterDetails(string body)
    {
        using var client = factory.CreateClient();
        using var response = await client.PostAsync("/api/auth/register", new StringContent(body, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var text = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(text);
        Assert.Equal("invalid_request", json.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("traceId").GetString()));
        Assert.DoesNotContain("private-body-marker", text);
        Assert.DoesNotContain("JsonException", text);
        Assert.False(json.RootElement.TryGetProperty("errors", out _));
    }

    [Fact]
    public async Task ApplicationNormalizesBeforeSemanticValidationRegardlessOfMvcAnnotations()
    {
        var email = $"Controller-{Guid.NewGuid():N}@example.test";
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            _ = Context(scope.ServiceProvider);
            await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync();
        }
        try
        {
            using var client = factory.CreateClient();
            using var response = await client.PostAsJsonAsync("/api/auth/register", new
            {
                email = new string(' ', 260) + email.ToUpperInvariant() + "  ",
                displayName = new string(' ', 110) + "Bạn học Controller" + new string(' ', 110),
                password = $"controller-passphrase-{Guid.NewGuid():N}"
            });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var account = (await response.Content.ReadFromJsonAsync<AuthUserResponse>())!;
            Assert.Equal(email.ToUpperInvariant(), account.Email);
            Assert.Equal("Bạn học Controller", account.DisplayName);
            Assert.Equal("Learner", Assert.Single(account.Roles));
            Assert.False(response.Headers.Contains("Set-Cookie"));
        }
        finally
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = Context(scope.ServiceProvider);
            var normalized = email.ToUpperInvariant();
            var ids = await db.Users.Where(user => user.NormalizedEmail == normalized).Select(user => user.Id).ToArrayAsync();
            await db.RefreshTokens.Where(token => ids.Contains(token.UserId)).ExecuteDeleteAsync();
            await db.Users.Where(user => ids.Contains(user.Id)).ExecuteDeleteAsync();
        }
    }

    private static KotobaDbContext Context(IServiceProvider services)
    {
        var db = services.GetRequiredService<KotobaDbContext>();
        Assert.Equal(KotobaApiFactory.TestDatabaseName, db.Database.GetDbConnection().Database);
        return db;
    }
}
