using Microsoft.Extensions.DependencyInjection;
using QuizFactory.Infrastructure.Generation;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Testcontainers.PostgreSql;

namespace QuizFactory.IntegrationTests.Persistence.Context;

/// <summary>
/// Запускает чистый PostgreSQL и API с начальной миграцией
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    /// <summary>
    /// Изолированный контейнер базы для набора тестов
    /// </summary>
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    /// <summary>
    /// Хост, который применяет миграцию при инициализации
    /// </summary>
    private WebApplicationFactory<Program> _app = null!;

    /// <summary>
    /// Сервисы приложения, прошедшего стартовые миграции
    /// </summary>
    public IServiceProvider Services => _app.Services;

    /// <summary>
    /// Запускает контейнер и хост приложения
    /// </summary>
    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        // Основной хост только создаёт схему, очередь запускают тесты генерации
        _app = CreateFactory().WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            var worker = services.SingleOrDefault(item => item.ImplementationType == typeof(GenerationWorker));
            if (worker is not null)
                services.Remove(worker);
        }));
        using var client = _app.CreateClient();
        using var response = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>
    /// Создаёт новый хост на той же базе
    /// </summary>
    public WebApplicationFactory<Program> CreateFactory() => new WebApplicationFactory<Program>()
        .WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Postgres"] = _postgres.GetConnectionString() })));

    /// <summary>
    /// Освобождает хост и контейнер даже после ошибки старта
    /// </summary>
    public async Task DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}
