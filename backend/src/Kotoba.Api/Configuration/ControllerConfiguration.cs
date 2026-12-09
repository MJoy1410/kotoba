using Kotoba.Api.ErrorHandling;
using Kotoba.Api.Filters;

namespace Kotoba.Api.Configuration;

public static class ControllerConfiguration
{
    public static IServiceCollection AddKotobaControllers(this IServiceCollection services)
    {
        services.AddScoped<SessionRequestFilter>();
        services.AddControllers(options =>
        {
            // The Application validators normalize and validate domain inputs before persistence.
            // MVC still rejects malformed JSON/body/query binding through [ApiController].
            options.ModelValidatorProviders.Clear();
            options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
        }).ConfigureApiBehaviorOptions(options =>
        {
            // Preserve the existing code/traceId contract and never echo formatter errors/input.
            options.InvalidModelStateResponseFactory = context => ApiProblemResults.Problem(
                context.HttpContext, 400, "invalid_request", "Invalid request.");
            options.SuppressMapClientErrors = true;
        });
        return services;
    }
}
