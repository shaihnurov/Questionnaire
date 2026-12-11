using System.Collections.Immutable;
using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Domain.Entities;

/// <summary>
/// Популярная тема и история её источников
/// </summary>
public sealed class Topic : AggregateRoot
{
    /// <summary>
    /// Снимки, принадлежащие теме
    /// </summary>
    private readonly List<SourceSnapshot> _snapshots = [];

    /// <summary>
    /// Название темы
    /// </summary>
    public string Title { get; private set; }

    /// <summary>
    /// Признак демонстрационной темы
    /// </summary>
    public bool IsDemo { get; private set; }

    /// <summary>
    /// Текущее место в рейтинге
    /// </summary>
    public int Rank { get; private set; }

    /// <summary>
    /// Наблюдения дневной посещаемости
    /// </summary>
    public ImmutableArray<DailyViews> ViewHistory { get; private set; } = [];

    /// <summary>
    /// Снимки материалов темы
    /// </summary>
    public IReadOnlyCollection<SourceSnapshot> Snapshots => _snapshots.AsReadOnly();

    /// <summary>
    /// Создаёт тему
    /// </summary>
    public Topic(string title, int rank, bool isDemo = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rank);
        Title = title.Trim();
        Rank = rank;
        IsDemo = isDemo;
    }

    /// <summary>
    /// Восстанавливает тему из базы
    /// </summary>
    private Topic() => Title = null!;

    /// <summary>
    /// Записывает наблюдение и обновляет рейтинг
    /// </summary>
    public void RecordViews(DateOnly day, int rank, long views)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rank);
        ArgumentOutOfRangeException.ThrowIfNegative(views);
        var observation = new DailyViews(day, rank, views);
        if (ViewHistory.Contains(observation))
            return;

        ViewHistory = [.. ViewHistory.Where(item => item.Day != day).Append(observation).OrderBy(item => item.Day)];
        Rank = ViewHistory[^1].Rank;
        Touch();
    }

    /// <summary>
    /// Добавляет неизменяемый снимок материалов
    /// </summary>
    public SourceSnapshot AddSnapshot(Uri url, DateTimeOffset retrievedAt, IEnumerable<SourceFragment> fragments, IEnumerable<SourceImage> images)
    {
        var snapshot = new SourceSnapshot(Id, url, retrievedAt, fragments, images);
        _snapshots.Add(snapshot);
        Touch();
        return snapshot;
    }
}
