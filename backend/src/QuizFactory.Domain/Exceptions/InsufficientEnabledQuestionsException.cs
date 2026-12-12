namespace QuizFactory.Domain.Exceptions;

/// <summary>
/// Викторина содержит недостаточно включённых вопросов для публикации
/// </summary>
public sealed class InsufficientEnabledQuestionsException(int requiredEnabledQuestions, int enabledQuestions)
    : InvalidOperationException($"Publication requires at least {requiredEnabledQuestions} enabled questions. This quiz has {enabledQuestions} enabled.")
{
    /// <summary>
    /// Минимум включённых вопросов для публикации
    /// </summary>
    public int RequiredEnabledQuestions { get; } = requiredEnabledQuestions;

    /// <summary>
    /// Число включённых вопросов на момент проверки
    /// </summary>
    public int EnabledQuestions { get; } = enabledQuestions;
}
