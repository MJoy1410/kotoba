using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Kotoba.Api.ErrorHandling;
using Kotoba.Api.Filters;
using Kotoba.Application.Accounts.Admin;
using Kotoba.Application.Authorization;
using Kotoba.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kotoba.Api.Controllers;

[ApiController]
[Route("api/admin/users")]
[Authorize(Roles = RoleNames.Admin)]
public sealed class AdminUsersController(IAccountAdministration accounts) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = Permissions.UsersManage)]
    public async Task<IActionResult> List([FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] string? query, CancellationToken cancellationToken)
    {
        var current = page ?? 1;
        var size = pageSize ?? 20;
        query = query?.Trim() ?? "";
        if (current is < 1 or > 100000 || size is < 1 or > 100 || query.Length > 100)
            return ApiProblemResults.Problem(HttpContext, 400, "validation_failed", "Account operation could not be completed.");
        return Ok(await accounts.ListAsync(current, size, query, cancellationToken));
    }

    [HttpPost("{id:guid}/roles")]
    [Authorize(Policy = Permissions.RolesManage)]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Roles([FromRoute] Guid id, [FromBody] ChangeRolesRequest request, CancellationToken cancellationToken)
        => ToResponse(await accounts.ChangeRolesAsync(Actor(), id, request, cancellationToken));

    [HttpPost("{id:guid}/status")]
    [Authorize(Policy = Permissions.UsersManage)]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Status([FromRoute] Guid id, [FromBody] ChangeAccountStatusRequest request, CancellationToken cancellationToken)
        => ToResponse(await accounts.ChangeStatusAsync(Actor(), id, request, cancellationToken));

    private AccountActor Actor() => new(Guid.Parse(User.FindFirstValue(JwtRegisteredClaimNames.Sub)!),
        User.FindFirstValue(JwtClaimNames.SecurityStamp)!, Guid.Parse(User.FindFirstValue(JwtClaimNames.SessionId)!));

    private IActionResult ToResponse(AccountChangeResult result)
    {
        if (result.Status == AccountChangeStatus.Succeeded) return Ok(result.Account!);
        var (status, code) = result.Status switch
        {
            AccountChangeStatus.InvalidSession => (401, "auth.invalid_session"),
            AccountChangeStatus.Forbidden => (403, "users.forbidden"),
            AccountChangeStatus.NotFound => (404, "users.not_found"),
            AccountChangeStatus.Changed => (409, "users.changed"),
            AccountChangeStatus.LastAdmin => (409, "users.last_admin"),
            _ => (400, "validation_failed")
        };
        return ApiProblemResults.Problem(HttpContext, status, code, "Account operation could not be completed.");
    }
}
