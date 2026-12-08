using Kotoba.Api.ErrorHandling;
using Microsoft.AspNetCore.Routing;

namespace Kotoba.Api.Configuration;

public static class ErrorHandlingConfiguration
{
    public static IServiceCollection AddKotobaErrorHandling(this IServiceCollection services)
    {
        services.AddProblemDetails();
        services.AddExceptionHandler<ApiExceptionHandler>();

        services.Configure<RouteHandlerOptions>(options =>
        {
            options.ThrowOnBadRequest = true;
        });

        return services;
    }
}