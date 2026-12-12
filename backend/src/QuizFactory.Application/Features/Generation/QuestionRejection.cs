namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Код для журнала, краткая ошибка для API и необязательная инструкция для модели
/// </summary>
public sealed record QuestionRejection(string Code, string Message, string? ModelReason = null);
