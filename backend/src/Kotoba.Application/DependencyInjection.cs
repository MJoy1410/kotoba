using Kotoba.Application.Authentication.Register;
using Microsoft.Extensions.DependencyInjection;

namespace Kotoba.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<RegisterUseCase>();
        services.AddScoped<Kotoba.Application.Curriculum.CurriculumUseCases>();
        services.AddScoped<Kotoba.Application.Curriculum.LessonContentUseCases>();
        services.AddScoped<Kotoba.Application.Authentication.Login.LoginUseCase>();

        services.AddScoped<Kotoba.Application.Kanji.KanjiUseCases>();

        services.AddScoped<Kotoba.Application.Media.MediaUseCases>();
        services.AddScoped<Kotoba.Application.Learning.PersonalLearningUseCases>();
        return services;
    }
}
