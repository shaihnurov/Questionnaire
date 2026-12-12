using QuizFactory.Application.Features.Generation;

namespace QuizFactory.Infrastructure.Generation;

/// <summary>
/// Настройки совместимого API
/// </summary>
public sealed class LlmOptions
{
    /// <summary>
    /// Базовый адрес API
    /// </summary>
    public string BaseUrl { get; init; } = "";

    /// <summary>
    /// Имя модели
    /// </summary>
    public string Model { get; init; } = "";

    /// <summary>
    /// Необязательный ключ авторизации
    /// </summary>
    public string? ApiKey { get; init; }

    /// <summary>
    /// Таймаут соединения
    /// </summary>
    public int ConnectTimeoutSeconds { get; init; } = 10;

    /// <summary>
    /// Таймаут запроса
    /// </summary>
    public int TimeoutSeconds { get; init; } = 180;

    /// <summary>
    /// Лимит токенов ответа
    /// </summary>
    public int MaxTokens { get; init; } = 4096;

    /// <summary>
    /// Температура генерации для каждого запроса к модели
    /// </summary>
    public double Temperature { get; init; } = 0.7;

    /// <summary>
    /// Проверяет конфигурацию без сетевых обращений
    /// </summary>
    public GenerationStatusDto Status => Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" &&
        uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0 && !string.IsNullOrWhiteSpace(Model) &&
        ConnectTimeoutSeconds > 0 && TimeoutSeconds > 0 && MaxTokens > 0
        ? new(true, null)
        : new(false, "Configure Llm__BaseUrl and Llm__Model to enable quiz generation. Set Llm__ApiKey if required by your endpoint.");
}
