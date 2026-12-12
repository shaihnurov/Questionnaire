using System.Collections.Immutable;
using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Domain.Entities;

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
    /// Исключает файлы старых снимков, полученных до загрузки описаний
    /// </summary>
    public IEnumerable<SourceImage> GetUsableImages() => Images.Where(image => !string.IsNullOrWhiteSpace(image.Description));

    /// <summary>
    /// Восстанавливает снимок из базы
    /// </summary>
    private SourceSnapshot() { }

    /// <summary>
    /// Восстанавливает сохранённый снимок материалов
    /// </summary>
    public SourceSnapshot(Guid id, Guid topicId, Uri url, DateTimeOffset retrievedAt, ImmutableArray<SourceFragment> fragments,
        ImmutableArray<SourceImage> images) =>
        (Id, TopicId, Url, RetrievedAt, Fragments, Images) = (id, topicId, url, retrievedAt, fragments, images);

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
            throw new ArgumentException("A snapshot needs an article URL and retrieval time.");
        if (Fragments.Any(item => item.Id == Guid.Empty || item.Number <= 0 || string.IsNullOrWhiteSpace(item.Text)) ||
            Fragments.DistinctBy(item => item.Id).Count() != Fragments.Length || Fragments.DistinctBy(item => item.Number).Count() != Fragments.Length)
            throw new ArgumentException("Fragments require text, a unique ID and a unique positive number.", nameof(fragments));
        if (Images.Any(item => item.Id == Guid.Empty || !IsWebUrl(item.Url) || !IsWebUrl(item.FilePage) ||
                string.IsNullOrWhiteSpace(item.Author) || string.IsNullOrWhiteSpace(item.License) || string.IsNullOrWhiteSpace(item.Description)) ||
            Images.DistinctBy(item => item.Id).Count() != Images.Length)
            throw new ArgumentException("Images require a unique ID, URL, author, license and description.", nameof(images));

        TopicId = topicId;
        Url = url;
        RetrievedAt = retrievedAt.ToUniversalTime();
    }

    /// <summary>
    /// Проверяет адрес материала
    /// </summary>
    private static bool IsWebUrl(Uri? url) => url is { IsAbsoluteUri: true, Scheme: "https" or "http" };
}
