namespace QuizFactory.Application.Features.Quizzes;

/// <summary>
/// Викторина для редактора с вопросами и исходным снимком
/// </summary>
public sealed record QuizDetailsDto(Guid Id, string Kind, string Status, long Version, QuizTopicDto Topic,
    QuizSourceSnapshotDto SourceSnapshot, IReadOnlyList<QuizQuestionDto> Questions);
