using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using QuizFactory.Application.Common.Behaviors;
using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Features.Adaptation;
using QuizFactory.Application.Features.Play;

namespace QuizFactory.Application;

/// <summary>
/// Регистрация прикладного слоя
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Подключает MediatR, валидаторы и поведение валидации
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<Features.Generation.GenerationQueueSignal>();
        services.AddScoped<Features.Generation.GenerationQueue>();
        services.AddScoped<Features.Quizzes.QuizEditor>();
        services.AddScoped<PlayService>();
        services.AddScoped<IStartingDifficultyProvider, PlayerStartingDifficultyProvider>();

        var assembly = typeof(DependencyInjection).Assembly;

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);
        services.AddMediatR(configuration =>
        {
            configuration.RegisterServicesFromAssembly(assembly);
            configuration.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        return services;
    }
}
