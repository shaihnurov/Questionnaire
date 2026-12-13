using QuizFactory.Application.Exceptions;
using QuizFactory.Application.Features.Generation;
using QuizFactory.Infrastructure.Generation;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace QuizFactory.IntegrationTests.Generation;

/// <summary>
/// Проверка протокола Chat Completions без внешних запросов
/// </summary>
public sealed class ModelClientTests
{
    /// <summary>
    /// Проверяет единственный повтор, лимит токенов и выбор режима
    /// </summary>
    [Theory]
    [InlineData(400, false)]
    [InlineData(429, true)]
    [InlineData(503, true)]
    [InlineData(0, true)]
    public async Task HandlesTransientErrorsAndSchemaFallback(int status, bool schema)
    {
        var calls = 0;
        using var client = new HttpClient(new Transport(async (request, token) =>
        {
            calls++;
            Assert.Equal("https://example.test/v1/chat/completions", request.RequestUri!.AbsoluteUri);
            Assert.Equal("Bearer test-key", request.Headers.Authorization!.ToString());
            var body = await request.Content!.ReadFromJsonAsync<JsonElement>(token);
            Assert.Equal(321, body.GetProperty("max_tokens").GetInt32());
            Assert.Equal(0.35, body.GetProperty("temperature").GetDouble());
            Assert.Equal(calls == 1 || schema, body.TryGetProperty("response_format", out _));
            if (calls == 1)
            {
                if (status == 0)
                    throw new TaskCanceledException();
                return new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent("response_format json_schema not supported") };
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"choices":[{"finish_reason":"stop","message":{"content":"{}"}}]}""") };
        }));
        var options = new LlmOptions { BaseUrl = "https://example.test/v1/", Model = "sample", ApiKey = "test-key", MaxTokens = 321, Temperature = 0.35 };
        var generator = new OpenAiCompatibleQuestionGenerator(client, options);
        var result = await generator.GenerateAsync(new QuestionRequest("system", "user", "{}"), default);
        Assert.Equal(2, calls);
        Assert.Equal(schema, result.UsedSchema);
        Assert.Equal("{}", result.Content);
    }

    /// <summary>
    /// Использует температуру по умолчанию и повышает её по раундам до установленного предела
    /// </summary>
    [Theory]
    [InlineData(0, 0.7)]
    [InlineData(1, 0.85)]
    [InlineData(2, 1.0)]
    [InlineData(3, 1.0)]
    public async Task SchedulesRegenerationTemperature(int round, double expected)
    {
        using var client = new HttpClient(new Transport(async (request, token) =>
        {
            var body = await request.Content!.ReadFromJsonAsync<JsonElement>(token);
            Assert.Equal(expected, body.GetProperty("temperature").GetDouble(), 8);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"choices":[{"finish_reason":"stop","message":{"content":"{}"}}]}""") };
        }));
        var generator = new OpenAiCompatibleQuestionGenerator(client, new LlmOptions { BaseUrl = "https://example.test", Model = "sample" });
        await generator.GenerateAsync(new QuestionRequest("system", "user", "{}", round), default);
    }

    /// <summary>
    /// Не передаёт тело ошибки и ключ пользователю
    /// </summary>
    [Fact]
    public async Task RejectsUnauthorizedWithoutExposingSecrets()
    {
        using var client = new HttpClient(new Transport((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent("private content") })));
        var generator = new OpenAiCompatibleQuestionGenerator(client, new LlmOptions { BaseUrl = "https://example.test", Model = "sample", ApiKey = "test-key" });
        var error = await Assert.ThrowsAsync<GenerationException>(() => generator.GenerateAsync(new QuestionRequest("system", "user", "{}"), default));
        Assert.Equal("The model endpoint returned HTTP 401.", error.Message);
    }

    /// <summary>
    /// Подмена транспорта
    /// </summary>
    private sealed class Transport(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        /// <inheritdoc/>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request, cancellationToken);
    }
}
