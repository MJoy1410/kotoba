using System.Diagnostics;

namespace Kotoba.Api.Configuration;

public static class ErrorHandlingMiddleware
{
    public static IApplicationBuilder UseKotobaBindingErrors(this IApplicationBuilder app) => app.UseStatusCodePages(async statusContext =>
    {
        var context = statusContext.HttpContext;
        var status = context.Response.StatusCode;
        // MVC unsupported content-type rejection can return an empty 415 before an action.
        if (status is not (400 or 413 or 415)) return;
        var code = status switch { 413 => "payload_too_large", 415 => "unsupported_media_type", _ => "invalid_request" };
        await Results.Problem(statusCode: status, title: "Invalid request.", extensions: new Dictionary<string, object?>
        {
            ["code"] = code, ["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier
        }).ExecuteAsync(context);
    });
}
