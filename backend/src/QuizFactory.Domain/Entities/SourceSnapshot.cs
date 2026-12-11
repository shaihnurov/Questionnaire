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
                string.IsNullOrWhiteSpace(item.Author) || string.IsNullOrWhiteSpace(item.License) || string.IsNullOrWhiteSpace(item.Description)) ||
            Images.DistinctBy(item => item.Id).Count() != Images.Length)
            throw new ArgumentException("Изображения должны содержать уникальный идентификатор, URL, автора, лицензию и описание.", nameof(images));

        TopicId = topicId;
        Url = url;
        RetrievedAt = retrievedAt.ToUniversalTime();
    }

    /// <summary>
    /// Проверяет адрес материала
    /// </summary>
    private static bool IsWebUrl(Uri? url) => url is { IsAbsoluteUri: true, Scheme: "https" or "http" };
}
