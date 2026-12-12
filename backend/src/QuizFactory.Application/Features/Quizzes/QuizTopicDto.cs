namespace QuizFactory.Application.Features.Quizzes;

/// <summary>
/// Тема викторины и её название
/// </summary>
public sealed record QuizTopicDto(Guid Id, string Title);
