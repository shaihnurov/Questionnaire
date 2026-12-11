using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace QuizFactory.Persistence;

/// <summary>
/// Регистрация слоя хранения данных
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Подключает PostgreSQL и проверку доступности базы
    /// </summary>
    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<QuizFactoryDbContext>(options => options.UseNpgsql(configuration.GetConnectionString("Postgres")));
        services.AddHealthChecks().AddDbContextCheck<QuizFactoryDbContext>("postgres");
        return services;
    }
}
