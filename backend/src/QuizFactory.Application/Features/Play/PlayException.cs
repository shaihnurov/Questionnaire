namespace QuizFactory.Application.Features.Play;

/// <summary>
/// Ошибка игрового сценария с программным кодом
/// </summary>
public sealed class PlayException(int status, string code, string message) : Exception(message)
{
    /// <summary>
    /// Код HTTP
    /// </summary>
    public int Status { get; } = status;

    /// <summary>
    /// Стабильный код причины
    /// </summary>
    public string Code { get; } = code;
}
