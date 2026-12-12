namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Отказ в операции с очередью
/// </summary>
public sealed class QueueException(int status, string code, string message, string? stage = null, Guid? jobId = null) : Exception(message)
{
    /// <summary>
    /// Код HTTP
    /// </summary>
    public int Status { get; } = status;

    /// <summary>
    /// Стабильный код причины
    /// </summary>
    public string Code { get; } = code;

    /// <summary>
    /// Этап задания
    /// </summary>
    public string? Stage { get; } = stage;

    /// <summary>
    /// Активное задание
    /// </summary>
    public Guid? JobId { get; } = jobId;
}
