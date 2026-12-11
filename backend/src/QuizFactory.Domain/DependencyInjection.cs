using Microsoft.Extensions.DependencyInjection;

namespace QuizFactory.Domain;

/// <summary>
/// Регистрация слоя предметной области
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Подключает слой, у которого пока нет сервисов
    /// </summary>
    public static IServiceCollection AddDomain(this IServiceCollection services) => services;
}
