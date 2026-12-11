using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Application.Features.Topics;

/// <summary>
/// Материалы статьи, полученные из источника
/// </summary>
public sealed record TopicMaterials(Uri Url, DateTimeOffset RetrievedAt, IReadOnlyList<SourceFragment> Fragments, IReadOnlyList<SourceImage> Images);
