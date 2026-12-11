using MediatR;

namespace QuizFactory.Application.Features.Topics.Queries.ListTopics;

/// <summary>
/// Запрашивает текущий рейтинг и демонстрационные темы
/// </summary>
public sealed record ListTopicsQuery : IRequest<IReadOnlyList<TopicSummaryDto>>;
