using Kotoba.Api.ErrorHandling;

namespace Kotoba.Api.Configuration;

public static class ErrorHandlingConfiguration
{
    public static IServiceCollection AddKotobaErrorHandling(this IServiceCollection services)
    {
        services.AddProblemDetails();
        services.AddExceptionHandler<ApiExceptionHandler>();

        return services;
    }
}
