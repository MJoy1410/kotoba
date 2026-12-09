using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Kotoba.Api.ErrorHandling;
using Kotoba.Application.Curriculum;
using Kotoba.Infrastructure.Authentication;
using Microsoft.AspNetCore.Mvc;

namespace Kotoba.Api.Controllers;

public abstract class CurriculumControllerBase : ControllerBase
{
    protected CurriculumActor Actor() => new(Guid.Parse(User.FindFirstValue(JwtRegisteredClaimNames.Sub)!),
        User.FindFirstValue(JwtClaimNames.SecurityStamp)!, Guid.Parse(User.FindFirstValue(JwtClaimNames.SessionId)!));

    protected static CurriculumQuery Query(int? page, int? pageSize, string? query) => new(page ?? 1, pageSize ?? 20, query ?? "");

    protected IActionResult Respond(CurriculumResult result, bool created = false)
    {
        if (result.Error is null)
        {
            if (!created) return Ok(result.Value);
            var location = result.Value is CourseView c ? $"/api/admin/courses?query={c.Slug}" : $"/api/admin/courses/{((LessonView)result.Value!).CourseId}/lessons?query={((LessonView)result.Value).Slug}";
            return Created(location, result.Value);
        }
        if (result.Errors is not null) return ApiProblemResults.Validation(HttpContext, result.Errors);
        var status = result.Error switch
        {
            "auth.invalid_session" => 401,
            "curriculum.forbidden" => 403,
            "curriculum.not_found" => 404,
            "validation_failed" => 400,
            _ => 409
        };
        return ApiProblemResults.Problem(HttpContext, status, result.Error, "Curriculum operation could not be completed.");
    }
}
