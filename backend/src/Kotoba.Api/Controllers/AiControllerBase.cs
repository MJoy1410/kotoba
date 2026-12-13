using Kotoba.Api.ErrorHandling;
using Kotoba.Application.Curriculum;
using Microsoft.AspNetCore.Mvc;

namespace Kotoba.Api.Controllers;

public abstract class AiControllerBase : CurriculumControllerBase
{
    // AI failures carry their own ai.* codes; map them to transport status codes without
    // leaking provider detail. Anything unmapped stays 409 like the curriculum controllers.
    protected IActionResult AiRespond(CurriculumResult result)
    {
        if (result.Error is null) return Ok(result.Value);
        if (result.Errors is not null) return ApiProblemResults.Validation(HttpContext, result.Errors);
        var status = result.Error switch
        {
            "auth.invalid_session" => 401,
            "validation_failed" => 400,
            "ai.forbidden" or "curriculum.forbidden" => 403,
            "ai.not_found" or "curriculum.not_found" => 404,
            "ai.quota" or "ai.limit_reached" => 429,
            "ai.provider_error" or "ai.invalid_output" => 502,
            "ai.timeout" => 504,
            _ => 409
        };
        return ApiProblemResults.Problem(HttpContext, status, result.Error, "AI request could not be completed.");
    }
}
