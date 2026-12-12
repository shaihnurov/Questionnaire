namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Безопасное сообщение об ошибке генерации
/// </summary>
public sealed class GenerationException(string message, string? reasonCode = null) : Exception(message)
{
    /// <summary>
    /// Код ошибки проверки ответа модели для журнала
    /// </summary>
    public string? ReasonCode { get; } = reasonCode;
}
