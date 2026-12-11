using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace QuizFactory.IntegrationTests;

/// <summary>
/// Проверяет подключение HTTP-инфраструктуры
/// </summary>
public class ApiScaffoldTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    /// <summary>
    /// Возвращает 503, когда строка подключения не задана
    /// </summary>
    [Fact]
    public async Task HealthReportsMissingPostgresConfiguration()
    {
        await using var app = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Postgres"] = "" })));
        using var client = app.CreateClient();
        using var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// Останавливает запуск, если настроенный PostgreSQL недоступен
    /// </summary>
    [Fact]
    public async Task StartupFailsWhenConfiguredPostgresIsUnavailable()
    {
        await using var app = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Postgres"] = "Host=127.0.0.1;Port=1;Timeout=1" })));
        Assert.ThrowsAny<NpgsqlException>(() =>
        {
            using var client = app.CreateClient();
        });
    }

    /// <summary>
    /// Публикует документ OpenAPI
    /// </summary>
    [Fact]
    public async Task OpenApiDocumentIsAvailable()
    {
        using var client = factory.CreateClient();
        var document = await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json");

        Assert.True(document.TryGetProperty("openapi", out _));
    }

    /// <summary>
    /// Возвращает ProblemDetails со стабильным кодом ошибки
    /// </summary>
    [Theory]
    [InlineData("/missing", HttpStatusCode.NotFound, "not_found")]
    [InlineData("/test-errors/validation", HttpStatusCode.BadRequest, "validation_failed")]
    [InlineData("/test-errors/unexpected", HttpStatusCode.InternalServerError, "internal_error")]
    public async Task ErrorsUseProblemDetails(string path, HttpStatusCode status, string code)
    {
        await using var app = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Production")
            .ConfigureServices(services => services.AddControllers().AddApplicationPart(typeof(TestErrorsController).Assembly)));
        using var client = app.CreateClient();
        using var response = await client.GetAsync(path);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(code, problem.GetProperty("code").GetString());
        if (status == HttpStatusCode.BadRequest)
        {
            Assert.Equal("Обязательное поле.", problem.GetProperty("errors").GetProperty("Title")[0].GetString());
        }
    }
}

/// <summary>
/// Создаёт исключения для проверки обработки HTTP-ошибок
/// </summary>
[ApiController]
[Route("test-errors")]
public class TestErrorsController : ControllerBase
{
    /// <summary>
    /// Имитирует ошибку прикладной валидации
    /// </summary>
    [HttpGet("validation")]
    public IActionResult Validation() => throw new ValidationException([new ValidationFailure("Title", "Обязательное поле.")]);

    /// <summary>
    /// Имитирует непредвиденное исключение
    /// </summary>
    [HttpGet("unexpected")]
    public IActionResult Unexpected() => throw new InvalidOperationException("Ошибка для теста.");
}
