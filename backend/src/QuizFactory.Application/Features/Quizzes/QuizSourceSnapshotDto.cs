namespace QuizFactory.Application.Features.Quizzes;

/// <summary>
/// Ссылка на ревизию статьи, по которой создана викторина
/// </summary>
public sealed record QuizSourceSnapshotDto(Guid Id, Uri Url);
