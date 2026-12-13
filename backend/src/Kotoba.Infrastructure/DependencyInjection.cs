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
        services.AddScoped<Kotoba.Infrastructure.Curriculum.CurriculumStore>();
        services.AddScoped<Kotoba.Application.Curriculum.ICurriculumStore>(sp => sp.GetRequiredService<Kotoba.Infrastructure.Curriculum.CurriculumStore>());
        services.AddScoped<Kotoba.Application.Curriculum.ILessonContentStore>(sp => sp.GetRequiredService<Kotoba.Infrastructure.Curriculum.CurriculumStore>());

        services.AddScoped<Kotoba.Application.Kanji.IKanjiStore>(sp => sp.GetRequiredService<Kotoba.Infrastructure.Curriculum.CurriculumStore>());

        services.AddSingleton<Kotoba.Application.Media.IMediaFiles, Kotoba.Infrastructure.Media.LocalMediaFiles>();
        services.AddScoped<Kotoba.Application.Media.IMediaStore>(sp => sp.GetRequiredService<Kotoba.Infrastructure.Curriculum.CurriculumStore>());
        services.AddScoped<Kotoba.Application.Learning.IPersonalLearningStore>(sp => sp.GetRequiredService<Kotoba.Infrastructure.Curriculum.CurriculumStore>());

        services.AddScoped<Kotoba.Infrastructure.OpenJLPT.OpenJlptSeeder>();
        services.AddKotobaAi(configuration);
        return services;
    }
}
