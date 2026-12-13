using QuizFactory.Domain.ValueObjects;
using System.Collections.Immutable;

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
    /// Идентификатор статьи в английской Wikipedia
    /// </summary>
    public long? WikipediaPageId { get; private set; }

    /// <summary>
    /// Ссылка на статью
    /// </summary>
    public Uri? SourceUrl { get; private set; }

    /// <summary>
    /// Краткое описание из ленты
    /// </summary>
    public string? Summary { get; private set; }

    /// <summary>
    /// День последнего попадания в рейтинг
    /// </summary>
    public DateOnly? RankingDay { get; private set; }

    /// <summary>
    /// Тема входит в опубликованный рейтинг
    /// </summary>
    public bool IsTrending { get; private set; }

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
    /// Восстанавливает сохранённую тему как демонстрационную
    /// </summary>
    public Topic(SourceSnapshot snapshot, string title, int rank, long version, long? wikipediaPageId, Uri? sourceUrl, string? summary,
        DateOnly? rankingDay, bool isTrending, ImmutableArray<DailyViews> viewHistory) : base(snapshot.TopicId, version)
    {
        Title = title;
        Rank = rank;
        WikipediaPageId = wikipediaPageId;
        SourceUrl = sourceUrl;
        Summary = summary;
        RankingDay = rankingDay;
        IsTrending = isTrending;
        ViewHistory = viewHistory;
        IsDemo = true;
        _snapshots.Add(snapshot);
    }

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
        Rank = ViewHistory.Last(item => item.Rank.HasValue).Rank!.Value;
        Touch();
    }

    /// <summary>
    /// Обновляет позицию и статистику статьи из ленты
    /// </summary>
    public void PublishRanking(DateOnly day, RankedTopic article)
    {
        var historical = ViewHistory.ToDictionary(item => item.Day);
        foreach (var observation in article.History.Where(item => item.Day < day))
        {
            historical.TryGetValue(observation.Day, out var existing);
            historical[observation.Day] = observation with { Rank = existing?.Rank };
        }

        historical[day] = new DailyViews(day, article.Rank, article.Views);
        var history = historical.Values.OrderBy(item => item.Day).ToArray();
        if (IsTrending && RankingDay == day && Title == article.Title && SourceUrl == article.Url &&
            Summary == article.Summary && ViewHistory.SequenceEqual(history))
            return;

        WikipediaPageId = article.PageId;
        SourceUrl = article.Url;
        Summary = article.Summary;
        Title = article.Title;
        Rank = article.Rank;
        RankingDay = day;
        IsTrending = true;
        ViewHistory = [.. history];
        Touch();
    }

    /// <summary>
    /// Убирает тему из текущего рейтинга, сохраняя наблюдения и материалы
    /// </summary>
    public void LeaveRanking()
    {
        if (!IsTrending)
            return;

        IsTrending = false;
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
