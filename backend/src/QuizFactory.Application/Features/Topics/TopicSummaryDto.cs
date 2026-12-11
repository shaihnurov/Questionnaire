using QuizFactory.Domain.Entities;
using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Application.Features.Topics;

/// <summary>
/// Тема и статистика для списка редактора
/// </summary>
public sealed record TopicSummaryDto(Guid Id, string Title, string Source, Uri? SourceUrl, string? Summary, bool IsDemo, int? Rank, long? Views,
    IReadOnlyList<DailyViews> ViewHistory)
{
    /// <summary>
    /// Формирует представление темы из сохраняемых данных
    /// </summary>
    public static TopicSummaryDto From(Topic topic) => new(topic.Id, topic.Title, topic.IsDemo ? "Demo" : "Wikipedia", topic.SourceUrl, topic.Summary,
        topic.IsDemo, topic.IsDemo || topic.RankingDay is null ? null : topic.Rank,
        topic.RankingDay is { } day ? topic.ViewHistory.FirstOrDefault(item => item.Day == day)?.Views : null, topic.IsDemo ? [] : topic.ViewHistory);
}
