using Kotoba.Application.Authentication.Interfaces;
using Kotoba.Application.Authentication.Register;
using Kotoba.Application.Authentication.Shared;
using Kotoba.Application.Authorization;
using Kotoba.Infrastructure.Identity;
using Kotoba.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Kotoba.Infrastructure.Authentication.Register;

public sealed class UserRegistration : IUserRegistration
{
    private readonly KotobaDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole<Guid>> _roleManager;
    private readonly IUserClaimsPrincipalFactory<ApplicationUser> _principalFactory;
    private readonly IdentityOptions _identityOptions;

    public UserRegistration(
        KotobaDbContext context,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole<Guid>> roleManager,
        IUserClaimsPrincipalFactory<ApplicationUser> principalFactory,
        IOptions<IdentityOptions> identityOptions)
    {
        _context = context;
        _userManager = userManager;
        _roleManager = roleManager;
        _principalFactory = principalFactory;
        _identityOptions = identityOptions.Value;
    }

    public async Task<RegisterResult> CreateLearnerAsync(
        string email,
        string password,
        string displayName,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var existingUser = await _userManager.FindByEmailAsync(email);

        if (existingUser is not null)
        {
            return RegisterResult.EmailInUse();
        }

        if (!await _roleManager.RoleExistsAsync(RoleNames.Learner))
        {
            throw new InvalidOperationException("The Learner role is missing.");
        }

        var user = new ApplicationUser
        {
            Email = email,
            DisplayName = displayName
        };

        user.UserName = user.Id.ToString("N");

        try
        {
            await using var transaction = await _context.Database
                .BeginTransactionAsync(cancellationToken);

            var createResult = await _userManager.CreateAsync(user, password);

            if (!createResult.Succeeded)
            {
                if (createResult.Errors.Any(error =>
                    error.Code == nameof(IdentityErrorDescriber.DuplicateEmail)))
                {
                    return RegisterResult.EmailInUse();
                }

                EnsureSucceeded(createResult, "create user");
            }

            var roleResult = await _userManager.AddToRoleAsync(
                user,
                RoleNames.Learner);

            EnsureSucceeded(roleResult, "assign Learner role");

            var response = await CreateResponseAsync(user);

            await transaction.CommitAsync(cancellationToken);

            return RegisterResult.Success(response);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                TableName: "users",
                ConstraintName: "ux_users_normalized_email"
            })
        {
            _context.Entry(user).State = EntityState.Detached;

            return RegisterResult.EmailInUse();
        }
    }

    private async Task<AuthUserResponse> CreateResponseAsync(ApplicationUser user)
    {
        var principal = await _principalFactory.CreateAsync(user);
        var claimOptions = _identityOptions.ClaimsIdentity;

        var email = user.Email
            ?? throw new InvalidOperationException("User email is missing.");

        var roles = principal.FindAll(claimOptions.RoleClaimType)
            .Select(claim => claim.Value)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var permissions = principal.FindAll(Permissions.ClaimType)
            .Select(claim => claim.Value)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return new AuthUserResponse(
            user.Id,
            email,
            user.DisplayName,
            roles,
            permissions);
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (result.Succeeded)
        {
            return;
        }

        var errorCodes = string.Join(
            "; ",
            result.Errors.Select(error => error.Code));

        throw new InvalidOperationException(
            $"Could not {operation}: {errorCodes}");
    }
}