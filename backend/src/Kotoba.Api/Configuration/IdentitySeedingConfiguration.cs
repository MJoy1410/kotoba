using Kotoba.Infrastructure.Identity;

namespace Kotoba.Api.Configuration;

public static class IdentitySeedingConfiguration
{
    public static async Task<bool> SeedIdentityIfRequestedAsync(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>("SeedIdentity"))
        {
            return false;
        }

        if (!app.Environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "Identity seeding is only enabled in Development.");
        }

        await using var scope = app.Services.CreateAsyncScope();

        var seeder = scope.ServiceProvider.GetRequiredService<IdentitySeeder>();

        await seeder.SeedAsync();

        app.Logger.LogInformation("Identity seed completed.");

        return true;
    }
}
