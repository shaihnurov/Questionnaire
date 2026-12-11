using QuizFactory.Domain.Entities;
using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Application.Features.Topics;

/// <summary>
/// Снимок материалов с атрибуцией
/// </summary>
public sealed record TopicSnapshotDto(Guid Id, Uri Url, DateTimeOffset RetrievedAt, IReadOnlyList<SourceFragment> Fragments, IReadOnlyList<SourceImage> Images)
{
    /// <summary>
    /// Формирует представление снимка
    /// </summary>
    public static TopicSnapshotDto From(SourceSnapshot snapshot) =>
        new(snapshot.Id, snapshot.Url, snapshot.RetrievedAt, snapshot.Fragments, snapshot.GetUsableImages().ToArray());
}
