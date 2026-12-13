namespace QuizFactory.Application.Features.Adaptation;

/// <summary>
/// Событие изменения или сохранения стартовой сложности
/// </summary>
public sealed record AdaptationEventDto(Guid Id, DateTimeOffset OccurredAt, string Signal, Guid AttemptId, string QuizKind, string TopicTitle,
    decimal ScorePercent, int OldValue, int NewValue, string Reason);
