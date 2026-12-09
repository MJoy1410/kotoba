using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Kotoba.Api.ErrorHandling;

public static class ApiProblemResults
{
    public static ObjectResult Problem(HttpContext context, int status, string code, string title)
    {
        var factory = context.RequestServices.GetRequiredService<ProblemDetailsFactory>();
        var details = factory.CreateProblemDetails(context, statusCode: status, title: title);
        details.Extensions["code"] = code;
        details.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;
        return new ObjectResult(details) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    }

    public static ObjectResult Validation(HttpContext context, IReadOnlyDictionary<string, string[]> errors)
    {
        var modelState = new ModelStateDictionary();
        foreach (var (field, messages) in errors)
            foreach (var message in messages) modelState.AddModelError(field, message);
        var factory = context.RequestServices.GetRequiredService<ProblemDetailsFactory>();
        var details = factory.CreateValidationProblemDetails(context, modelState, statusCode: 400, title: "Request validation failed.");
        details.Extensions["code"] = "validation_failed";
        details.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;
        return new ObjectResult(details) { StatusCode = 400, ContentTypes = { "application/problem+json" } };
    }
}
