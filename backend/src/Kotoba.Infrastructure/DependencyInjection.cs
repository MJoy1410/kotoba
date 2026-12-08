using Kotoba.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Kotoba.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddKotobaDatabase(configuration);
        services.AddKotobaIdentity();
        services.AddKotobaTokenServices();

        return services;
    }
}
