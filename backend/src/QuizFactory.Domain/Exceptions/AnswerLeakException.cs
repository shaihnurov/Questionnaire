namespace QuizFactory.Domain.Exceptions;

/// <summary>
/// Вопрос раскрывает правильный ответ совпадающими словами
/// </summary>
public sealed class AnswerLeakException(IReadOnlyCollection<string> words)
    : ArgumentException($"The question reveals words from the correct answer: {string.Join(", ", words)}.");
