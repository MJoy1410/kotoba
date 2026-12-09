using Kotoba.Api.Configuration;
using Kotoba.Api.ErrorHandling;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace Kotoba.Api.Filters;

public sealed class SessionRequestFilter(IOptions<WebOptions> options) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        if (!request.IsHttps)
        {
            context.Result = ApiProblemResults.Problem(context.HttpContext, 400, "https_required", "Request is not allowed.");
            return;
        }
        var origins = request.Headers.Origin;
        if (origins.Count != 1 || !options.Value.AllowedOrigins.Contains(origins[0], StringComparer.Ordinal))
        {
            context.Result = ApiProblemResults.Problem(context.HttpContext, 403, "origin_not_allowed", "Request is not allowed.");
            return;
        }
        await next();
    }
}
