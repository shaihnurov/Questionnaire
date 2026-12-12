namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Краткая ошибка для API и необязательная подробная инструкция для модели
/// </summary>
public sealed record QuestionRejection(string Message, string? ModelReason = null);
