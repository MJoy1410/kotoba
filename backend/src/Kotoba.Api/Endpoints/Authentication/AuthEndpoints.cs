using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Kotoba.Application.Authentication.Shared;
using Kotoba.Application.Authorization;
using Kotoba.Infrastructure.Authentication;
using Kotoba.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using Kotoba.Application.Authentication.Register;

namespace Kotoba.Api.Endpoints.Authentication;

public static class AuthEndpoints
{


    public static RouteGroupBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/auth");
        group.MapSessionEndpoints();
        group.MapGoogleEndpoints();

        group.MapPost("/register", RegisterAsync)
            .AllowAnonymous();

        group.MapGet("/me", GetMeAsync)
            .RequireAuthorization();

        return group;
    }

    private static async Task<Results<Created<AuthUserResponse>, ValidationProblem, ProblemHttpResult>> RegisterAsync(
    RegisterRequest request,
    RegisterUseCase useCase,
    HttpContext httpContext,
    CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(request, cancellationToken);
        var traceId = Activity.Current?.Id ?? httpContext.TraceIdentifier;

        switch (result.Status)
        {
            case RegisterStatus.Succeeded:
                var user = result.User
                    ?? throw new InvalidOperationException(
                        "Registration succeeded without a user.");

                return TypedResults.Created(
                    uri: (string?)null,
                    value: user);

            case RegisterStatus.ValidationFailed:
                return TypedResults.ValidationProblem(
                    errors: result.Errors.ToDictionary(
                        entry => entry.Key,
                        entry => entry.Value,
                        StringComparer.Ordinal),
                    title: "Request validation failed.",
                    extensions: new Dictionary<string, object?>
                    {
                        ["code"] = "validation_failed",
                        ["traceId"] = traceId
                    });

            case RegisterStatus.EmailInUse:
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Email is already in use.",
                    extensions: new Dictionary<string, object?>
                    {
                        ["code"] = "auth.email_in_use",
                        ["traceId"] = traceId
                    });

            default:
                throw new InvalidOperationException(
                    "Unsupported registration result.");
        }
    }

    private static async Task<Results<Ok<AuthUserResponse>, ChallengeHttpResult>> GetMeAsync(
        ClaimsPrincipal principal,
        KotobaDbContext context,
        CancellationToken cancellationToken)
    {
        var subject = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);

        if (!Guid.TryParse(subject, out var userId) || userId == Guid.Empty)
        {
            return TypedResults.Challenge();
        }

        var user = await context.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == userId, cancellationToken);

        if (user is null)
        {
            return TypedResults.Challenge();
        }

        var email = user.Email
            ?? throw new InvalidOperationException("User email is missing.");

        var roles = principal.FindAll(JwtClaimNames.Role)
            .Select(claim => claim.Value)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var permissions = principal.FindAll(Permissions.ClaimType)
            .Select(claim => claim.Value)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var response = new AuthUserResponse(
            user.Id,
            email,
            user.DisplayName,
            roles,
            permissions);

        return TypedResults.Ok(response);
    }
}
