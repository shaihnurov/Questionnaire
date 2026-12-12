namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Сообщения модели и схема ответа
/// </summary>
public sealed record QuestionRequest(string SystemPrompt, string UserPrompt, string Schema, int RegenerationRound = 0);
