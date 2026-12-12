namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Безопасное сообщение об ошибке генерации
/// </summary>
public sealed class GenerationException(string message, string? reasonCode = null, string? modelReason = null) : Exception(message)
{
    /// <summary>
    /// Код ошибки проверки ответа модели для журнала
    /// </summary>
    public string? ReasonCode { get; } = reasonCode;

    /// <summary>
    /// Подробность для модели, которая не попадает в ошибку задания
    /// </summary>
    public string? ModelReason { get; } = modelReason;
}
