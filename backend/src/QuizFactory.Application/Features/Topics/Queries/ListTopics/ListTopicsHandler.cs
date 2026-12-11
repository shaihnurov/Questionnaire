using MediatR;
using QuizFactory.Application.Common.Interfaces.Repositories;

namespace QuizFactory.Application.Features.Topics.Queries.ListTopics;

/// <summary>
/// Читает текущий рейтинг
/// </summary>
public sealed class ListTopicsHandler(ITopicRepository topics) : IRequestHandler<ListTopicsQuery, IReadOnlyList<TopicSummaryDto>>
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<TopicSummaryDto>> Handle(ListTopicsQuery request, CancellationToken cancellationToken) => topics.ListAsync(cancellationToken);
}
