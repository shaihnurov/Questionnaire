namespace QuizFactory.Application.Features.Quizzes;

/// <summary>
/// Ошибка операции редактора с кодом для клиента
/// </summary>
public sealed class QuizEditorException(int status, string code, string message) : Exception(message)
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
