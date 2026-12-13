using MediatR;
using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Application.Features.Topics.Queries.GetTopic;

/// <summary>
/// Открывает снимок темы и при необходимости загружает материалы
/// </summary>
public sealed class GetTopicHandler(ITopicRepository topics, ITopicSource source, GenerationRequirements requirements, IGenerationJobRepository jobs,
    IQuizEditorQueries quizzes) : IRequestHandler<GetTopicQuery, TopicDetailsDto?>
{
    /// <inheritdoc/>
    public async Task<TopicDetailsDto?> Handle(GetTopicQuery request, CancellationToken cancellationToken)
    {
        var topic = await topics.GetAsync(request.Id, cancellationToken);
        if (topic is null)
            return null;

        var snapshot = topic.Snapshots.OrderByDescending(item => item.RetrievedAt).ThenBy(item => item.Id).FirstOrDefault();
        if (snapshot is null && topic.WikipediaPageId is { } pageId)
            snapshot = await topics.SaveFirstSnapshotAsync(topic, await source.GetMaterialsAsync(pageId, cancellationToken), cancellationToken);

        var reason = requirements.GetIneligibilityReason(snapshot);
        return new TopicDetailsDto(TopicSummaryDto.From(topic), snapshot is null ? null : TopicSnapshotDto.From(snapshot), reason is null, reason,
            await jobs.ReadAsync(null, topic.Id, cancellationToken), await quizzes.ListEditorQuizzesAsync(topic.Id, cancellationToken));
    }
}
