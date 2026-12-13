using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using QuizFactory.Infrastructure.Generation;
using QuizFactory.IntegrationTests.Api.Controllers;

namespace QuizFactory.IntegrationTests.Api;

/// <summary>
/// Проверяет подключение HTTP-инфраструктуры
/// </summary>
public class ApiScaffoldTests(TestApiFactory factory) : IClassFixture<TestApiFactory>
{
    /// <summary>
    /// Отключает обработку очереди и возвращает 503 без строки подключения
    /// </summary>
    [Fact]
    public async Task HealthReportsMissingPostgresConfiguration()
    {
        using var client = factory.CreateClient();
        var worker = Assert.Single(factory.Services.GetServices<IHostedService>().OfType<GenerationWorker>());
        await worker.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));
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
        await using var app = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Postgres"] = "" })));
        using var client = app.CreateClient();
        var document = await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json");

        Assert.True(document.TryGetProperty("openapi", out _));
        Assert.Equal("../", document.GetProperty("servers")[0].GetProperty("url").GetString());
        var paths = document.GetProperty("paths");
        Assert.True(paths.GetProperty("/quizzes/{id}").TryGetProperty("get", out _));
        var ready = paths.GetProperty("/quizzes/{id}/ready").GetProperty("post");
        Assert.True(ready.GetProperty("responses").TryGetProperty("422", out _));
        var schemas = document.GetProperty("components").GetProperty("schemas");
        Assert.Contains("version", schemas.GetProperty("QuizVersionRequest").GetProperty("required").EnumerateArray().Select(value => value.GetString()));
        var readiness = schemas.GetProperty("QuizReadinessProblemDetails").GetProperty("properties");
        Assert.True(readiness.TryGetProperty("requiredEnabledQuestions", out _));
        Assert.True(readiness.TryGetProperty("enabledQuestions", out _));
    }

    /// <summary>
    /// Открывает Swagger UI в окружении Compose и использует общую схему OpenAPI
    /// </summary>
    [Fact]
    public async Task SwaggerUiUsesRelativeOpenApiDocumentInProduction()
    {
        await using var app = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        using var client = app.CreateClient();

        var index = await client.GetStringAsync("/swagger/index.html");
        Assert.Contains("Swagger UI", index);
        Assert.Contains("src=\"index.js\"", index);
        var initializer = await client.GetStringAsync("/swagger/index.js");
        Assert.Contains("../openapi/v1.json", initializer);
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

    /// <summary>
    /// Проверяет формат отказа в готовности с обоими счётчиками
    /// </summary>
    [Fact]
    public async Task QuizReadinessProblemContainsCounts()
    {
        await using var app = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Production")
            .ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Postgres"] = "" }))
            .ConfigureServices(services => services.AddControllers().AddApplicationPart(typeof(TestErrorsController).Assembly)));
        using var client = app.CreateClient();
        using var response = await client.GetAsync("/test-errors/quiz-readiness");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("insufficient_enabled_questions", problem.GetProperty("code").GetString());
        Assert.Equal(4, problem.GetProperty("requiredEnabledQuestions").GetInt32());
        Assert.Equal(3, problem.GetProperty("enabledQuestions").GetInt32());
    }

    /// <summary>
    /// Проверяет обязательную версию и закрытое тело HTTP-команды
    /// </summary>
    [Theory]
    [InlineData("PUT", "/questions/06a8b422-e90b-413f-a4c6-de4dd35b93d5", """{"text":"Question","options":[{"text":"A","isCorrect":true}]}""")]
    [InlineData("PUT", "/questions/06a8b422-e90b-413f-a4c6-de4dd35b93d5", """{"version":0,"text":"Question","options":[],"difficulty":2}""")]
    [InlineData("PUT", "/questions/06a8b422-e90b-413f-a4c6-de4dd35b93d5", """{"version":0,"text":"Question","options":[{"text":"A"}]}""")]
    [InlineData("POST", "/questions/06a8b422-e90b-413f-a4c6-de4dd35b93d5/enable", "{}")]
    [InlineData("POST", "/questions/06a8b422-e90b-413f-a4c6-de4dd35b93d5/disable", "{}")]
    [InlineData("POST", "/ready", "{}")]
    public async Task RejectsInvalidQuizWriteBody(string method, string path, string body)
    {
        await using var app = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Postgres"] = "" })));
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), $"/quizzes/{Guid.NewGuid()}{path}")
        {
            Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
        };
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
