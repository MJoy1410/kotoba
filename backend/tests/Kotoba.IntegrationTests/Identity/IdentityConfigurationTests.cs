using Kotoba.Infrastructure.Identity;
using Kotoba.Infrastructure.Persistence;
using Kotoba.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Claims;
using Kotoba.Application.Authorization;

namespace Kotoba.IntegrationTests.Identity;

public class IdentityConfigurationTests : IClassFixture<KotobaApiFactory>
{
    private readonly KotobaApiFactory _factory;

    public IdentityConfigurationTests(KotobaApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task UsesCustomIdentityServicesAndConnectsToTestDatabase()
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        var services = scope.ServiceProvider;
        var context = services.GetRequiredService<KotobaDbContext>();

        var userStore = services.GetRequiredService<IUserStore<ApplicationUser>>();
        var principalFactory = services.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>();

        Assert.IsType<KotobaUserStore>(userStore);
        Assert.IsType<KotobaClaimsPrincipalFactory>(principalFactory);

        Assert.Equal(
            "Npgsql.EntityFrameworkCore.PostgreSQL",
            context.Database.ProviderName);

        Assert.Equal(
            KotobaApiFactory.TestDatabaseName,
            context.Database.GetDbConnection().Database);

        Assert.True(
            await context.Database.CanConnectAsync(),
            "Cannot connect to the PostgreSQL test database.");
    }
    [Theory]
    [InlineData("get")]
    [InlineData("add")]
    [InlineData("replace")]
    [InlineData("remove")]
    [InlineData("find-users")]
    public async Task RejectsPersistedUserClaimOperations(string operationName)
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var user = new ApplicationUser
        {
            UserName = "unsupported-claims-test"
        };

        var claim = new Claim(Permissions.ClaimType, Permissions.LearningUse);
        var replacement = new Claim(Permissions.ClaimType, Permissions.AiUse);

        Func<Task> operation = operationName switch
        {
            "get" => () => userManager.GetClaimsAsync(user),
            "add" => () => userManager.AddClaimAsync(user, claim),
            "replace" => () => userManager.ReplaceClaimAsync(user, claim, replacement),
            "remove" => () => userManager.RemoveClaimAsync(user, claim),
            "find-users" => () => userManager.GetUsersForClaimAsync(claim),
            _ => throw new ArgumentOutOfRangeException(nameof(operationName))
        };

        var exception = await Assert.ThrowsAsync<NotSupportedException>(operation);

        Assert.Contains(
            "does not support persisted user claims",
            exception.Message);
    }

    [Fact]
    public async Task RejectsSessionInvalidationWithoutTransaction()
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        var services = scope.ServiceProvider;
        var context = services.GetRequiredService<KotobaDbContext>();
        var invalidator = services.GetRequiredService<RoleSessionInvalidator>();

        Assert.Null(context.Database.CurrentTransaction);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => invalidator.InvalidateAsync(RoleNames.Moderator));

        Assert.Equal(
            "Role session invalidation requires an active transaction.",
            exception.Message);
    }
}