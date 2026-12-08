using Kotoba.Application.Authentication.Register;
using Kotoba.Application.Authorization;
using Kotoba.Infrastructure.Identity;
using Kotoba.Infrastructure.Persistence;
using Kotoba.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Claims;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Kotoba.IntegrationTests.Authentication;

[Collection("Identity database")]
public class UserRegistrationTests : IClassFixture<KotobaApiFactory>
{
    private readonly KotobaApiFactory _factory;
    private const string PrincipalFailureMessage =
    "Simulated principal creation failure.";

    public UserRegistrationTests(KotobaApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task CreatesLearnerAndCommitsExpectedAccount()
    {
        await SeedIdentityAsync();

        var email = $"Register-{Guid.NewGuid():N}@Example.test";
        var password = $"  Aa1!{Guid.NewGuid():N}  ";

        try
        {
            var result = await RegisterAsync(new RegisterRequest
            {
                Email = $"  {email}  ",
                Password = password,
                DisplayName = "  Học viên Kotoba  "
            });

            Assert.Equal(RegisterStatus.Succeeded, result.Status);
            Assert.NotNull(result.User);
            Assert.Empty(result.Errors);

            Assert.Equal(email, result.User.Email);
            Assert.Equal("Học viên Kotoba", result.User.DisplayName);
            Assert.Equal(RoleNames.Learner, Assert.Single(result.User.Roles));

            Assert.Equal(
                new[] { Permissions.AiUse, Permissions.LearningUse },
                result.User.Permissions
                    .OrderBy(permission => permission, StringComparer.Ordinal)
                    .ToArray());

            await using var scope = _factory.Services.CreateAsyncScope();

            var services = scope.ServiceProvider;
            var context = GetTestContext(services);
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

            var user = await context.Users
                .AsNoTracking()
                .SingleAsync(x => x.Id == result.User.Id);

            Assert.Equal(email, user.Email);
            Assert.Equal("Học viên Kotoba", user.DisplayName);
            Assert.Equal(user.Id.ToString("N"), user.UserName);
            Assert.True(user.IsActive);
            Assert.False(user.EmailConfirmed);
            Assert.False(string.IsNullOrWhiteSpace(user.PasswordHash));

            Assert.True(await userManager.CheckPasswordAsync(user, password));
            Assert.False(await userManager.CheckPasswordAsync(user, password.Trim()));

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

    [Fact]
    public async Task RejectsDuplicateEmailRegardlessOfCaseWithoutChangingExistingUser()
    {
        await SeedIdentityAsync();

        var email = $"Register-{Guid.NewGuid():N}@Example.test";
        var password = $"Aa1!{Guid.NewGuid():N}";
        var otherPassword = $"Bb2!{Guid.NewGuid():N}";

        try
        {
            var first = await RegisterAsync(new RegisterRequest
            {
                Email = email,
                Password = password,
                DisplayName = "Original learner"
            });

            Assert.Equal(RegisterStatus.Succeeded, first.Status);
            Assert.NotNull(first.User);

            var duplicate = await RegisterAsync(new RegisterRequest
            {
                Email = email.ToLowerInvariant(),
                Password = otherPassword,
                DisplayName = "Changed learner"
            });

            Assert.Equal(RegisterStatus.EmailInUse, duplicate.Status);
            Assert.Null(duplicate.User);
            Assert.Empty(duplicate.Errors);

            await using var scope = _factory.Services.CreateAsyncScope();

            var services = scope.ServiceProvider;
            var context = GetTestContext(services);
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
            var normalizedEmail = userManager.NormalizeEmail(email);

            var users = await context.Users
                .AsNoTracking()
                .Where(x => x.NormalizedEmail == normalizedEmail)
                .ToListAsync();

            var user = Assert.Single(users);

            Assert.Equal(first.User.Id, user.Id);
            Assert.Equal(email, user.Email);
            Assert.Equal("Original learner", user.DisplayName);

            Assert.True(await userManager.CheckPasswordAsync(user, password));
            Assert.False(await userManager.CheckPasswordAsync(user, otherPassword));
        }
        finally
        {
            await CleanupAsync(email);
        }
    }

    [Fact]
    public async Task RollsBackUserAndRoleAssignmentWhenPrincipalCreationFails()
    {
        await SeedIdentityAsync();

        var email = $"Rollback-{Guid.NewGuid():N}@example.test";
        var probe = new RegistrationFailureProbe();

        try
        {
            await using var failingFactory = _factory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IUserClaimsPrincipalFactory<ApplicationUser>>();

                    services.AddScoped<IUserClaimsPrincipalFactory<ApplicationUser>>(
                        provider => new FailingPrincipalFactory(
                            GetTestContext(provider),
                            probe));
                });
            });

            await using (var scope = failingFactory.Services.CreateAsyncScope())
            {
                var services = scope.ServiceProvider;
                var context = GetTestContext(services);

                var useCase = services.GetRequiredService<RegisterUseCase>();

                var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    useCase.ExecuteAsync(new RegisterRequest
                    {
                        Email = email,
                        Password = $"Aa1!{Guid.NewGuid():N}",
                        DisplayName = "Rollback test"
                    }));

                Assert.Equal(PrincipalFailureMessage, exception.Message);
                Assert.Null(context.Database.CurrentTransaction);
            }

            Assert.NotEqual(Guid.Empty, probe.UserId);

            await using var verificationScope = _factory.Services.CreateAsyncScope();

            var verificationServices = verificationScope.ServiceProvider;
            var verificationContext = GetTestContext(verificationServices);

            var userManager = verificationServices
                .GetRequiredService<UserManager<ApplicationUser>>();

            var normalizedEmail = userManager.NormalizeEmail(email);
            var userId = probe.UserId;

            Assert.False(await verificationContext.Users
                .AnyAsync(x => x.Id == userId || x.NormalizedEmail == normalizedEmail));

            Assert.False(await verificationContext.UserRoles
                .AnyAsync(x => x.UserId == userId));

            Assert.False(await verificationContext.RefreshTokens
                .AnyAsync(x => x.UserId == userId));
        }
        finally
        {
            await CleanupAsync(email);
        }
    }

    [Fact]
    public async Task HandlesConcurrentDuplicateEmailThroughUniqueConstraint()
    {
        await SeedIdentityAsync();

        var email = $"Race-{Guid.NewGuid():N}@Example.test";
        var interceptor = new RegistrationInsertInterceptor(email);

        var passwords = new[]
        {
        $"Aa1!{Guid.NewGuid():N}",
        $"Bb2!{Guid.NewGuid():N}"
    };

        var requests = new[]
        {
        new RegisterRequest
        {
            Email = email,
            Password = passwords[0],
            DisplayName = "First contender"
        },
        new RegisterRequest
        {
            Email = email.ToLowerInvariant(),
            Password = passwords[1],
            DisplayName = "Second contender"
        }
    };

        try
        {
            await using var racingFactory = _factory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddDbContext<KotobaDbContext>(options =>
                    {
                        options.AddInterceptors(interceptor);
                    });
                });
            });

            var firstTask = RegisterAsync(requests[0], racingFactory);
            var secondTask = RegisterAsync(requests[1], racingFactory);

            var results = await Task.WhenAll(firstTask, secondTask);

            Assert.Equal(2, interceptor.InsertArrivals);
            Assert.Equal(1, interceptor.UniqueViolations);

            var winner = Assert.Single(
                results,
                result => result.Status == RegisterStatus.Succeeded);

            var duplicate = Assert.Single(
                results,
                result => result.Status == RegisterStatus.EmailInUse);

            Assert.NotNull(winner.User);
            Assert.Empty(winner.Errors);
            Assert.Null(duplicate.User);
            Assert.Empty(duplicate.Errors);

            var winnerIndex = Array.FindIndex(
                results,
                result => result.Status == RegisterStatus.Succeeded);

            await using var scope = _factory.Services.CreateAsyncScope();

            var services = scope.ServiceProvider;
            var context = GetTestContext(services);
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
            var normalizedEmail = userManager.NormalizeEmail(email);

            var users = await context.Users
                .AsNoTracking()
                .Where(x => x.NormalizedEmail == normalizedEmail)
                .ToListAsync();

            var user = Assert.Single(users);

            Assert.Equal(winner.User.Id, user.Id);
            Assert.Equal(requests[winnerIndex].Email, user.Email);
            Assert.Equal(requests[winnerIndex].DisplayName, user.DisplayName);

            Assert.True(await userManager.CheckPasswordAsync(
                user,
                passwords[winnerIndex]));

            Assert.False(await userManager.CheckPasswordAsync(
                user,
                passwords[1 - winnerIndex]));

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
    private async Task SeedIdentityAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        _ = GetTestContext(scope.ServiceProvider);

        await scope.ServiceProvider
            .GetRequiredService<IdentitySeeder>()
            .SeedAsync();
    }

    private async Task<RegisterResult> RegisterAsync(
        RegisterRequest request,
        WebApplicationFactory<Program>? factory = null)
    {
        await using var scope = (factory ?? _factory)
            .Services.CreateAsyncScope();

        var context = GetTestContext(scope.ServiceProvider);

        var useCase = scope.ServiceProvider
            .GetRequiredService<RegisterUseCase>();
        var result = await useCase.ExecuteAsync(request);

        Assert.Null(context.Database.CurrentTransaction);

        Assert.DoesNotContain(
            context.ChangeTracker.Entries<ApplicationUser>(),
            entry => entry.State == EntityState.Added);

        return result;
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

    private sealed class RegistrationFailureProbe
    {
        public Guid UserId { get; set; }
    }

    private sealed class FailingPrincipalFactory : IUserClaimsPrincipalFactory<ApplicationUser>
    {
        private readonly KotobaDbContext _context;
        private readonly RegistrationFailureProbe _probe;

        public FailingPrincipalFactory(KotobaDbContext context, RegistrationFailureProbe probe)
        {
            _context = context;
            _probe = probe;
        }

        public async Task<ClaimsPrincipal> CreateAsync(ApplicationUser user)
        {
            Assert.NotNull(_context.Database.CurrentTransaction);

            Assert.True(await _context.Users
                .AsNoTracking()
                .AnyAsync(x => x.Id == user.Id));

            var learnerRoleId = await _context.Roles
                .Where(x => x.Name == RoleNames.Learner)
                .Select(x => x.Id)
                .SingleAsync();

            Assert.True(await _context.UserRoles
                .AnyAsync(x => x.UserId == user.Id && x.RoleId == learnerRoleId));

            _probe.UserId = user.Id;

            throw new InvalidOperationException(PrincipalFailureMessage);
        }
    }
}
