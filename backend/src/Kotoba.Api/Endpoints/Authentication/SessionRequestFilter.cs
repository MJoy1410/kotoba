using System.Diagnostics;
using Kotoba.Api.Configuration;
using Microsoft.Extensions.Options;

namespace Kotoba.Api.Endpoints.Authentication;

public sealed class SessionRequestFilter(IOptions<WebOptions> options) : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var request = context.HttpContext.Request;
        if (!request.IsHttps) return Reject(context.HttpContext, 400, "https_required");
        var origins = request.Headers.Origin;
        if (origins.Count != 1 || !options.Value.AllowedOrigins.Contains(origins[0], StringComparer.Ordinal))
            return Reject(context.HttpContext, 403, "origin_not_allowed");
        return next(context);
    }

    private static ValueTask<object?> Reject(HttpContext context, int status, string code) => new(TypedResults.Problem(
        statusCode: status, title: "Request is not allowed.", extensions: new Dictionary<string, object?>
        {
            ["code"] = code, ["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier
        }));
}
