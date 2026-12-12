namespace QuizFactory.Application.Features.Quizzes;

/// <summary>
/// Ссылка на викторину со страницы темы
/// </summary>
public sealed record QuizSummaryDto(Guid Id, string Kind, string Status, DateTimeOffset? GenerationQueuedAt);
