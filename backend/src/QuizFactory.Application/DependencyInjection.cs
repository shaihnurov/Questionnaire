using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using QuizFactory.Application.Common.Behaviors;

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
        services.AddScoped<Features.Generation.GenerationQueue>();
        services.AddScoped<Features.Quizzes.QuizEditor>();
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
