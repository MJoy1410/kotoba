using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Kotoba.Api.Authentication;
using Kotoba.Api.ErrorHandling;
using Kotoba.Api.Filters;
using Kotoba.Application.Authentication.Interfaces;
using Kotoba.Application.Authentication.Login;
using Kotoba.Application.Authentication.Register;
using Kotoba.Application.Authentication.Shared;
using Kotoba.Application.Authorization;
using Kotoba.Infrastructure.Authentication;
using Kotoba.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kotoba.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(RegisterUseCase registration, LoginUseCase login, IAuthenticationSessions sessions, KotobaDbContext db) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken cancellationToken)
    {
        var result = await registration.ExecuteAsync(request, cancellationToken);
        return result.Status switch
        {
            RegisterStatus.Succeeded => StatusCode(201, result.User ?? throw new InvalidOperationException("Registration succeeded without a user.")),
            RegisterStatus.ValidationFailed => ApiProblemResults.Validation(HttpContext, result.Errors),
            RegisterStatus.EmailInUse => ApiProblemResults.Problem(HttpContext, 409, "auth.email_in_use", "Email is already in use."),
            _ => throw new InvalidOperationException("Unsupported registration result.")
        };
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
        => SessionResponse(await login.ExecuteAsync(request, cancellationToken));

    [HttpPost("refresh")]
    [AllowAnonymous]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        var result = await sessions.RefreshAsync(Request.Cookies[RefreshCookie.Name], cancellationToken);
        if (result.Status != SessionStatus.Succeeded) RefreshCookie.Delete(HttpContext);
        return SessionResponse(result);
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await sessions.LogoutAsync(Request.Cookies[RefreshCookie.Name], cancellationToken);
        RefreshCookie.Delete(HttpContext);
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId) || userId == Guid.Empty)
            return Challenge();
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(row => row.Id == userId, cancellationToken);
        if (user is null) return Challenge();
        return Ok(new AuthUserResponse(user.Id, user.Email ?? throw new InvalidOperationException("User email is missing."),
            user.DisplayName, User.FindAll(JwtClaimNames.Role).Select(claim => claim.Value).Distinct(StringComparer.Ordinal).ToArray(),
            User.FindAll(Permissions.ClaimType).Select(claim => claim.Value).Distinct(StringComparer.Ordinal).ToArray()));
    }

    private IActionResult SessionResponse(SessionResult result)
    {
        if (result.Status == SessionStatus.Succeeded)
        {
            if (result.Response is null || result.RefreshToken is null) throw new InvalidOperationException("Session succeeded without tokens.");
            RefreshCookie.Append(HttpContext, result);
            return Ok(result.Response);
        }
        if (result.Status == SessionStatus.ValidationFailed) return ApiProblemResults.Validation(HttpContext, result.Errors);
        Response.Headers.WWWAuthenticate = "Bearer";
        return ApiProblemResults.Problem(HttpContext, 401,
            result.Status == SessionStatus.InvalidCredentials ? "auth.invalid_credentials" : "auth.invalid_session", "Authentication failed.");
    }
}
