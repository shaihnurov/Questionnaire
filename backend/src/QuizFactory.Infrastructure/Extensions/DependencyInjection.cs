using Microsoft.Extensions.DependencyInjection;

namespace QuizFactory.Infrastructure.Extensions;

/// <summary>
/// Регистрация инфраструктурного слоя
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Подключает слой, у которого пока нет внешних интеграций
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services) => services;
}
