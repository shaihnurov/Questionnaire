using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Domain.Entities;

/// <summary>
/// Статья Wikipedia и её статистика
/// </summary>
public sealed record RankedTopic(long PageId, string Title, Uri Url, string? Summary, int Rank, long Views, IReadOnlyList<DailyViews> History);
