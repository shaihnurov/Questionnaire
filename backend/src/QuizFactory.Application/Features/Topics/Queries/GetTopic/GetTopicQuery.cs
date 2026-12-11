using MediatR;

namespace QuizFactory.Application.Features.Topics.Queries.GetTopic;

/// <summary>
/// Запрашивает материалы темы
/// </summary>
public sealed record GetTopicQuery(Guid Id) : IRequest<TopicDetailsDto?>;
