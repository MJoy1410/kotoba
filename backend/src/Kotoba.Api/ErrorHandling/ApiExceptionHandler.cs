using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;

namespace Kotoba.Api.ErrorHandling;

public sealed class ApiExceptionHandler : IExceptionHandler
{
    private readonly ILogger<ApiExceptionHandler> _logger;

    public ApiExceptionHandler(ILogger<ApiExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var statusCode = exception is BadHttpRequestException badRequest
            && badRequest.StatusCode is >= 400 and < 500
                ? badRequest.StatusCode
                : StatusCodes.Status500InternalServerError;

        var (code, title) = statusCode switch
        {
            StatusCodes.Status400BadRequest =>
                ("invalid_request", "Invalid request."),

            StatusCodes.Status413PayloadTooLarge =>
                ("payload_too_large", "Request body is too large."),

            StatusCodes.Status415UnsupportedMediaType =>
                ("unsupported_media_type", "Unsupported media type."),

            < 500 =>
                ("invalid_request", "Invalid request."),

            _ =>
                ("server_error", "An unexpected error occurred.")
        };

        var traceId = Activity.Current?.Id ?? httpContext.TraceIdentifier;

        if (statusCode >= 500)
        {
            _logger.LogError(
                "API request failed. ExceptionType: {ExceptionType}; TraceId: {TraceId}",
                exception.GetType().FullName,
                traceId);
        }

        await TypedResults.Problem(
            statusCode: statusCode,
            title: title,
            extensions: new Dictionary<string, object?>
            {
                ["code"] = code,
                ["traceId"] = traceId
            }).ExecuteAsync(httpContext);

        return true;
    }
}