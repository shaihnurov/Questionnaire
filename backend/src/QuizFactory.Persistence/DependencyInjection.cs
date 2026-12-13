using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Persistence.Context;
using QuizFactory.Persistence.Demo;
using QuizFactory.Persistence.Queries;
using QuizFactory.Persistence.Repositories;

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
        services.AddScoped<ITopicRepository, TopicRepository>();
        services.AddScoped<IQuizRepository, QuizRepository>();
        services.AddScoped<IQuizEditorQueries, QuizEditorQueries>();
        services.AddScoped<IPlayQuizQueries, PlayQuizQueries>();
        services.AddScoped<IGenerationJobRepository, GenerationJobRepository>();
        services.AddScoped<IAttemptRepository, AttemptRepository>();
        services.AddScoped<DemoSeedStore>();
        services.AddScoped<IPlayerAdaptationRepository, PlayerAdaptationRepository>();
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<QuizFactoryDbContext>());
        services.AddHealthChecks().AddDbContextCheck<QuizFactoryDbContext>("postgres");
        return services;
    }

    /// <summary>
    /// Применяет миграции PostgreSQL в отдельной области служб
    /// </summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<QuizFactoryDbContext>().Database.MigrateAsync(cancellationToken);
    }
}
