using MediatR;
using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Common.Interfaces.Repositories;

namespace QuizFactory.Application.Features.Topics.Commands.RefreshTopics;

/// <summary>
/// Получает и публикует рейтинг
/// </summary>
public sealed class RefreshTopicsHandler(ITopicSource source, ITopicRepository topics) : IRequestHandler<RefreshTopicsCommand, IReadOnlyList<TopicSummaryDto>>
{
    /// <inheritdoc/>
    public async Task<IReadOnlyList<TopicSummaryDto>> Handle(RefreshTopicsCommand request, CancellationToken cancellationToken)
    {
        await topics.PublishRankingAsync(await source.GetRankingAsync(cancellationToken), cancellationToken);
        return await topics.ListAsync(cancellationToken);
    }
}
