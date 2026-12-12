namespace QuizFactory.Application.Features.Quizzes;

/// <summary>
/// Состояние викторины после команды редактора
/// </summary>
public sealed record QuizMutationDto(Guid Id, string Status, long Version);
