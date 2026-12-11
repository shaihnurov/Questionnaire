namespace QuizFactory.Domain.Entities;

/// <summary>
/// Позиции в рейтинге за один день
/// </summary>
public sealed record TopicRanking(DateOnly Day, IReadOnlyList<RankedTopic> Topics);
