using Kotoba.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.Google;

namespace Kotoba.IntegrationTests.Fixtures;

public class KotobaApiFactory : WebApplicationFactory<Program>
{
    private readonly string mediaRoot = Path.Combine(Path.GetTempPath(), "kotoba-media-tests", Guid.NewGuid().ToString("N"));
    public const string TestDatabaseName = "kotoba_rebuild_check";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["SeedIdentity"] = "false",
                    ["Storage:RootPath"] = mediaRoot,
                    ["Authentication:Google:ClientId"] = "kotoba-test-client",
                    ["Authentication:Google:ClientSecret"] = "kotoba-test-secret",
                    ["Jwt:Issuer"] = "Kotoba.IntegrationTests",
                    ["Jwt:Audience"] = "Kotoba.TestClient",
                    ["Jwt:AccessTokenMinutes"] = "15",
                    ["Jwt:SigningKeyBase64"] = Convert.ToBase64String(
        RandomNumberGenerator.GetBytes(32))
                });
        });

        builder.ConfigureServices(services =>
        {
            services.PostConfigure<GoogleOptions>(GoogleDefaults.AuthenticationScheme, options =>
            {
                options.ClientId = "kotoba-test-client";
                options.ClientSecret = "kotoba-test-secret";
            });
            services.RemoveAll<IDbContextOptionsConfiguration<KotobaDbContext>>();
            services.RemoveAll<DbContextOptions<KotobaDbContext>>();

            services.AddDbContext<KotobaDbContext>((provider, options) =>
            {
                var configuration = provider.GetRequiredService<IConfiguration>();

                var connectionString = configuration.GetConnectionString("Kotoba")
                    ?? throw new InvalidOperationException(
                        "Connection string 'Kotoba' is missing.");

                var testConnection = new NpgsqlConnectionStringBuilder(connectionString)
                {
                    Database = TestDatabaseName
                };

                options.UseNpgsql(testConnection.ConnectionString);
            });
        });
    }
}
