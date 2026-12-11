namespace QuizFactory.Domain.ValueObjects;

/// <summary>
/// Вариант ответа с отметкой правильности
/// </summary>
public sealed record AnswerOption(string Text, bool IsCorrect);
