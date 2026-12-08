using Kotoba.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Kotoba.Infrastructure.Configuration;

public static class DatabaseConfiguration
{
    public static IServiceCollection AddKotobaDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Kotoba")
            ?? throw new InvalidOperationException("Connection string 'Kotoba' is missing.");

        services.AddDbContext<KotobaDbContext>(options =>
        {
            options.UseNpgsql(connectionString);
        });

        return services;
    }
}
