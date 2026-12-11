using System.Collections.Immutable;

namespace QuizFactory.Domain;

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

/// <summary>
/// Дневное наблюдение популярности
/// </summary>
public sealed record DailyViews(DateOnly Day, int Rank, long Views);

/// <summary>
/// Нумерованный фрагмент статьи
/// </summary>
public sealed record SourceFragment(Guid Id, int Number, string Text);

/// <summary>
/// Изображение источника с атрибуцией
/// </summary>
public sealed record SourceImage(Guid Id, Uri Url, string Author, string License, Uri FilePage);

/// <summary>
/// Неизменяемый снимок исходной статьи и изображений
/// </summary>
public sealed class SourceSnapshot
{
    /// <summary>
    /// Идентификатор снимка
    /// </summary>
    public Guid Id { get; private set; } = Guid.NewGuid();

    /// <summary>
    /// Идентификатор темы
    /// </summary>
    public Guid TopicId { get; private set; }

    /// <summary>
    /// Адрес исходной статьи
    /// </summary>
    public Uri Url { get; private set; } = null!;

    /// <summary>
    /// Время получения материалов
    /// </summary>
    public DateTimeOffset RetrievedAt { get; private set; }

    /// <summary>
    /// Снимок фрагментов статьи
    /// </summary>
    public ImmutableArray<SourceFragment> Fragments { get; private set; } = [];

    /// <summary>
    /// Снимок изображений с атрибуцией
    /// </summary>
    public ImmutableArray<SourceImage> Images { get; private set; } = [];

    /// <summary>
    /// Восстанавливает снимок из базы
    /// </summary>
    private SourceSnapshot() { }

    /// <summary>
    /// Проверяет и копирует исходные материалы
    /// </summary>
    internal SourceSnapshot(Guid topicId, Uri url, DateTimeOffset retrievedAt, IEnumerable<SourceFragment> fragments, IEnumerable<SourceImage> images)
    {
        ArgumentNullException.ThrowIfNull(fragments);
        ArgumentNullException.ThrowIfNull(images);
        Fragments = [.. fragments.OrderBy(fragment => fragment.Number)];
        Images = [.. images];

        if (!IsWebUrl(url) || retrievedAt == default)
            throw new ArgumentException("Для снимка нужны URL статьи и время получения.");
        if (Fragments.IsEmpty || Fragments.Any(item => item.Id == Guid.Empty || item.Number <= 0 || string.IsNullOrWhiteSpace(item.Text)) ||
            Fragments.DistinctBy(item => item.Id).Count() != Fragments.Length || Fragments.DistinctBy(item => item.Number).Count() != Fragments.Length)
            throw new ArgumentException("Фрагменты должны содержать текст, уникальный идентификатор и уникальный положительный номер.", nameof(fragments));
        if (Images.Any(item => item.Id == Guid.Empty || !IsWebUrl(item.Url) || !IsWebUrl(item.FilePage) ||
                string.IsNullOrWhiteSpace(item.Author) || string.IsNullOrWhiteSpace(item.License)) ||
            Images.DistinctBy(item => item.Id).Count() != Images.Length)
            throw new ArgumentException("Изображения должны содержать уникальный идентификатор, URL, автора и лицензию.", nameof(images));

        TopicId = topicId;
        Url = url;
        RetrievedAt = retrievedAt.ToUniversalTime();
    }

    /// <summary>
    /// Проверяет адрес материала
    /// </summary>
    private static bool IsWebUrl(Uri? url) => url is { IsAbsoluteUri: true, Scheme: "https" or "http" };
}
