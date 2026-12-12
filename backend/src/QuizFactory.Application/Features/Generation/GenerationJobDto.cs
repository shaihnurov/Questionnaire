namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Состояние задания и ссылки на результат
/// </summary>
public sealed record GenerationJobDto(
    Guid Id, Guid TopicId, string State, string Stage, int CompletedQuizzes, int TotalQuizzes, string? Error, QuizLinkDto[] Quizzes, FailedQuizDto[] FailedQuizzes);
