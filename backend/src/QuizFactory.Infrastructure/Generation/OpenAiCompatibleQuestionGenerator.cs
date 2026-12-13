using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Exceptions;
using QuizFactory.Application.Features.Generation;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace QuizFactory.Infrastructure.Generation;

/// <summary>
/// Клиент Chat Completions с ограниченными повторами
/// </summary>
public sealed class OpenAiCompatibleQuestionGenerator(HttpClient client, LlmOptions options) : IQuestionGenerator
{
    /// <inheritdoc/>
    public async Task<ModelResponse> GenerateAsync(QuestionRequest request, CancellationToken cancellationToken)
    {
        if (!options.Status.IsConfigured)
            throw new GenerationException(options.Status.Reason!);

        var schema = true;
        var retried = false;

        while (true)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
            try
            {
                using var message = CreateRequest(request, schema);
                using var response = await client.SendAsync(message, timeout.Token);
                var status = (int)response.StatusCode;

                if (response.IsSuccessStatusCode)
                    return await ReadAsync(response, schema, timeout.Token);

                if (schema && status is 400 or 422 or 501 && RejectsSchema(await response.Content.ReadAsStringAsync(timeout.Token)))
                {
                    schema = false;
                    continue;
                }

                if (retried || (status != 429 && status < 500))
                    throw new GenerationException($"The model endpoint returned HTTP {status}.");
            }
            catch (Exception ex) when ((ex is HttpRequestException or OperationCanceledException) && !cancellationToken.IsCancellationRequested)
            {
                if (retried)
                    throw new GenerationException("The model endpoint timed out or could not be reached.");
            }

            retried = true;
            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
        }
    }

    /// <summary>
    /// Определяет явный отказ в поддержке схемы
    /// </summary>
    private static bool RejectsSchema(string error)
    {
        var text = error.ToLowerInvariant();
        return (text.Contains("json_schema") || text.Contains("response_format")) &&
            (text.Contains("unsupported") || text.Contains("not supported") || text.Contains("does not support") || text.Contains("unknown parameter") || text.Contains("not implemented"));
    }

    /// <summary>
    /// Собирает запрос без вывода заголовков и сообщений в журнал
    /// </summary>
    private HttpRequestMessage CreateRequest(QuestionRequest request, bool schema)
    {
        var body = new Dictionary<string, object>
        {
            ["model"] = options.Model,
            ["messages"] = new[] { new { role = "system", content = request.SystemPrompt }, new { role = "user", content = request.UserPrompt } },
            ["max_tokens"] = options.MaxTokens,
            ["temperature"] = request.RegenerationRound == 0 ? options.Temperature : Math.Min(1.0, options.Temperature + 0.15 * request.RegenerationRound),
            ["stream"] = false
        };

        if (schema)
            body["response_format"] = new { type = "json_schema", json_schema = new { name = "quiz_questions", strict = true, schema = JsonSerializer.Deserialize<JsonElement>(request.Schema) } };

        var message = new HttpRequestMessage(HttpMethod.Post, options.BaseUrl.TrimEnd('/') + "/chat/completions") { Content = JsonContent.Create(body) };

        if (!string.IsNullOrWhiteSpace(options.ApiKey))
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);

        message.Headers.UserAgent.ParseAdd("QuestionnaireFactory/1.0");
        return message;
    }

    /// <summary>
    /// Извлекает причину остановки даже при отсутствии текста
    /// </summary>
    private static async Task<ModelResponse> ReadAsync(HttpResponseMessage response, bool schema, CancellationToken token)
    {
        try
        {
            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(token), cancellationToken: token);
            var choice = json.RootElement.GetProperty("choices")[0];
            var reason = choice.GetProperty("finish_reason").GetString();
            var content = reason == "stop" ? choice.GetProperty("message").GetProperty("content").GetString() : null;
            return new ModelResponse(content ?? "", reason, schema);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
        {
            throw new GenerationException("The model returned an invalid Chat Completions response.");
        }
    }
}