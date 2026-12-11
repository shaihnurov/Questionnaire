using MediatR;
using Microsoft.AspNetCore.Mvc;
using QuizFactory.Application.Features.Topics;
using QuizFactory.Application.Features.Topics.Commands.RefreshTopics;
using QuizFactory.Application.Features.Topics.Queries.GetTopic;
using QuizFactory.Application.Features.Topics.Queries.ListTopics;

namespace QuizFactory.Api.Controllers;

/// <summary>
/// Рейтинг и материалы тем редактора
/// </summary>
[ApiController]
[Route("topics")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
public sealed class TopicsController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Возвращает сохранённый рейтинг
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<TopicSummaryDto>), StatusCodes.Status200OK)]
    public Task<IReadOnlyList<TopicSummaryDto>> List(CancellationToken cancellationToken) =>
        sender.Send(new ListTopicsQuery(), cancellationToken);

    /// <summary>
    /// Обновляет рейтинг в Wikipedia
    /// </summary>
    [HttpPost("refresh")]
    [ProducesResponseType(typeof(IReadOnlyList<TopicSummaryDto>), StatusCodes.Status200OK)]
    public Task<IReadOnlyList<TopicSummaryDto>> Refresh(CancellationToken cancellationToken) =>
        sender.Send(new RefreshTopicsCommand(), cancellationToken);

    /// <summary>
    /// Возвращает материалы темы
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(TopicDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TopicDetailsDto>> Details(Guid id, CancellationToken cancellationToken)
    {
        var topic = await sender.Send(new GetTopicQuery(id), cancellationToken);
        return topic is null ? NotFound() : Ok(topic);
    }
}
