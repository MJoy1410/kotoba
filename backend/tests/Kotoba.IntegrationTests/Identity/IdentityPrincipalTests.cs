using Kotoba.Application.Authorization;
using Kotoba.Infrastructure.Identity;
using Kotoba.Infrastructure.Persistence;
using Kotoba.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Claims;

namespace Kotoba.IntegrationTests.Identity;

[Collection("Identity database")]
public class IdentityPrincipalTests : IClassFixture<KotobaApiFactory>
{
    private readonly KotobaApiFactory _factory;

    public IdentityPrincipalTests(KotobaApiFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData(RoleNames.Learner, null, 2, false, false)]
    [InlineData(RoleNames.Moderator, null, 6, true, false)]
    [InlineData(RoleNames.Admin, null, 11, true, true)]
    [InlineData(RoleNames.Learner, RoleNames.Moderator, 6, true, false)]
    [InlineData(RoleNames.Moderator, RoleNames.Admin, 11, true, true)]
    public async Task CreatesPrincipalWithExpectedPermissions(string roleName, string? secondRoleName, int expectedPermissionCount, bool canPublish, bool canManageUsers)
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        var services = scope.ServiceProvider;
        var context = services.GetRequiredService<KotobaDbContext>();

        Assert.Equal(
            KotobaApiFactory.TestDatabaseName,
            context.Database.GetDbConnection().Database);

        var seeder = services.GetRequiredService<IdentitySeeder>();
        await seeder.SeedAsync();

        await using var transaction = await context.Database.BeginTransactionAsync();

        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var principalFactory = services.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>();
        var authorization = services.GetRequiredService<IAuthorizationService>();

        var identifier = Guid.NewGuid().ToString("N");
        var password = $"Aa1!{Guid.NewGuid():N}";

        var user = new ApplicationUser
        {
            UserName = $"identity-{identifier}",
            Email = $"identity-{identifier}@example.test",
            DisplayName = "Identity integration test"
        };

        var createResult = await userManager.CreateAsync(user, password);

        Assert.True(
            createResult.Succeeded,
            string.Join("; ", createResult.Errors.Select(error => error.Code)));

        var roleResult = await userManager.AddToRoleAsync(user, roleName);

        Assert.True(
            roleResult.Succeeded,
            string.Join("; ", roleResult.Errors.Select(error => error.Code)));

        if (secondRoleName is not null)
        {
            var secondRoleResult = await userManager.AddToRoleAsync(user, secondRoleName);

            Assert.True(
                secondRoleResult.Succeeded,
                string.Join("; ", secondRoleResult.Errors.Select(error => error.Code)));
        }

        Assert.True(await userManager.CheckPasswordAsync(user, password));

        var principal = await principalFactory.CreateAsync(user);

        Assert.True(principal.Identity?.IsAuthenticated == true);
        Assert.True(principal.IsInRole(roleName));

        if (secondRoleName is not null)
        {
            Assert.True(principal.IsInRole(secondRoleName));
        }

        var permissions = principal.FindAll(Permissions.ClaimType)
            .Select(claim => claim.Value)
            .ToArray();

        Assert.Equal(expectedPermissionCount, permissions.Length);
        Assert.Equal(
            permissions.Length,
            permissions.Distinct(StringComparer.Ordinal).Count());

        Assert.Contains(Permissions.LearningUse, permissions);
        Assert.Contains(Permissions.AiUse, permissions);

        var publishResult = await authorization.AuthorizeAsync(
            principal, null, Permissions.ContentPublish);

        var manageUsersResult = await authorization.AuthorizeAsync(
            principal, null, Permissions.UsersManage);

        Assert.Equal(canPublish, publishResult.Succeeded);
        Assert.Equal(canManageUsers, manageUsersResult.Succeeded);

        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task FiltersInvalidRoleClaims()
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        var services = scope.ServiceProvider;
        var context = services.GetRequiredService<KotobaDbContext>();

        Assert.Equal(
            KotobaApiFactory.TestDatabaseName,
            context.Database.GetDbConnection().Database);

        await services.GetRequiredService<IdentitySeeder>().SeedAsync();

        await using var transaction = await context.Database.BeginTransactionAsync();

        var learnerRole = await context.Roles
            .SingleAsync(role => role.Name == RoleNames.Learner);

        context.RoleClaims.AddRange(
            new IdentityRoleClaim<Guid>
            {
                RoleId = learnerRole.Id,
                ClaimType = Permissions.ClaimType,
                ClaimValue = "test.unknown"
            },
            new IdentityRoleClaim<Guid>
            {
                RoleId = learnerRole.Id,
                ClaimType = "test_metadata",
                ClaimValue = Permissions.UsersManage
            });

        await context.SaveChangesAsync();

        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var principalFactory = services.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>();
        var authorization = services.GetRequiredService<IAuthorizationService>();

        var identifier = Guid.NewGuid().ToString("N");

        var user = new ApplicationUser
        {
            UserName = $"filter-{identifier}",
            Email = $"filter-{identifier}@example.test",
            DisplayName = "Claim filtering test"
        };

        var createResult = await userManager.CreateAsync(user, $"Aa1!{Guid.NewGuid():N}");

        Assert.True(
            createResult.Succeeded,
            string.Join("; ", createResult.Errors.Select(error => error.Code)));

        var roleResult = await userManager.AddToRoleAsync(user, RoleNames.Learner);

        Assert.True(
            roleResult.Succeeded,
            string.Join("; ", roleResult.Errors.Select(error => error.Code)));

        var principal = await principalFactory.CreateAsync(user);

        var permissions = principal.FindAll(Permissions.ClaimType)
            .Select(claim => claim.Value)
            .ToArray();

        Assert.Equal(2, permissions.Length);
        Assert.Contains(Permissions.LearningUse, permissions);
        Assert.Contains(Permissions.AiUse, permissions);

        Assert.DoesNotContain("test.unknown", permissions);
        Assert.DoesNotContain(Permissions.UsersManage, permissions);
        Assert.False(principal.HasClaim(
            "test_metadata", Permissions.UsersManage));

        var manageUsersResult = await authorization.AuthorizeAsync(
            principal, null, Permissions.UsersManage);

        Assert.False(manageUsersResult.Succeeded);

        await transaction.RollbackAsync();
    }

    [Theory]
    [InlineData(RoleNames.Moderator, true)]
    [InlineData(RoleNames.Learner, false)]
    public async Task RevokingRolePermissionInvalidatesOnlyAffectedUserSessions(string userRoleName, bool shouldInvalidate)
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
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var principalFactory = services.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>();
        var authorization = services.GetRequiredService<IAuthorizationService>();
        var invalidator = services.GetRequiredService<RoleSessionInvalidator>();

        var identifier = Guid.NewGuid().ToString("N");

        var user = new ApplicationUser
        {
            UserName = $"invalidation-{identifier}",
            Email = $"invalidation-{identifier}@example.test",
            DisplayName = "Session invalidation test"
        };

        var createResult = await userManager.CreateAsync(user, $"Aa1!{Guid.NewGuid():N}");

        Assert.True(
            createResult.Succeeded,
            string.Join("; ", createResult.Errors.Select(error => error.Code)));

        var roleResult = await userManager.AddToRoleAsync(user, userRoleName);

        Assert.True(
            roleResult.Succeeded,
            string.Join("; ", roleResult.Errors.Select(error => error.Code)));

        var originalStamp = await userManager.GetSecurityStampAsync(user);

        var refreshToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = $"{Guid.NewGuid():N}{Guid.NewGuid():N}",
            FamilyId = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow.AddMinutes(-1),
            ExpiresAt = DateTime.UtcNow.AddDays(1)
        };

        context.RefreshTokens.Add(refreshToken);
        await context.SaveChangesAsync();

        var userId = user.Id;
        var tokenId = refreshToken.Id;
        var originalVersion = refreshToken.Version;

        var originalPrincipal = await principalFactory.CreateAsync(user);
        var originalPublishResult = await authorization.AuthorizeAsync(
            originalPrincipal, null, Permissions.ContentPublish);

        Assert.Equal(shouldInvalidate, originalPublishResult.Succeeded);

        var moderatorRole = await roleManager.FindByNameAsync(RoleNames.Moderator);

        Assert.NotNull(moderatorRole);

        var removeResult = await roleManager.RemoveClaimAsync(
            moderatorRole,
            new Claim(Permissions.ClaimType, Permissions.ContentPublish));

        Assert.True(
            removeResult.Succeeded,
            string.Join("; ", removeResult.Errors.Select(error => error.Code)));

        await invalidator.InvalidateAsync(RoleNames.Moderator);

        context.ChangeTracker.Clear();

        var storedUser = await context.Users
            .AsNoTracking()
            .SingleAsync(candidate => candidate.Id == userId);

        var storedToken = await context.RefreshTokens
            .AsNoTracking()
            .SingleAsync(token => token.Id == tokenId);

        if (shouldInvalidate)
        {
            Assert.NotEqual(originalStamp, storedUser.SecurityStamp);
            Assert.NotNull(storedToken.RevokedAt);
            Assert.Equal("role_permissions_changed", storedToken.RevokedReason);
            Assert.NotEqual(originalVersion, storedToken.Version);
        }
        else
        {
            Assert.Equal(originalStamp, storedUser.SecurityStamp);
            Assert.Null(storedToken.RevokedAt);
            Assert.Null(storedToken.RevokedReason);
            Assert.Equal(originalVersion, storedToken.Version);
        }

        var updatedPrincipal = await principalFactory.CreateAsync(storedUser);

        var updatedPublishResult = await authorization.AuthorizeAsync(
            updatedPrincipal, null, Permissions.ContentPublish);

        Assert.False(updatedPublishResult.Succeeded);

        await transaction.RollbackAsync();
    }
}