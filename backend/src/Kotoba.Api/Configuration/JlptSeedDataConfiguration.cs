using Kotoba.Infrastructure.OpenJLPT;

namespace Kotoba.Api.Configuration;

public static class JlptSeedDataConfiguration
{
    public static async Task<bool> SeedJlptDataIfRequestedAsync(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>("SeedJlptData"))
        {
            return false;
        }

        if (!app.Environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "JLPT data seeding is only enabled in Development.");
        }

        await using var scope = app.Services.CreateAsyncScope();

        var seeder = scope.ServiceProvider.GetRequiredService<OpenJlptSeeder>();

        await seeder.SeedAsync();

        app.Logger.LogInformation("JLPT data seed completed.");

        return true;
    }
}