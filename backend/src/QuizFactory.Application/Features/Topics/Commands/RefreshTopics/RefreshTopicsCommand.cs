using MediatR;

namespace QuizFactory.Application.Features.Topics.Commands.RefreshTopics;

/// <summary>
/// Обновляет текущий рейтинг
/// </summary>
public sealed record RefreshTopicsCommand : IRequest<IReadOnlyList<TopicSummaryDto>>;
