using MediatR;
using Microsoft.AspNetCore.Mvc;
using QuizFactory.Api.Headers;
using QuizFactory.Application.Features.Adaptation;
using QuizFactory.Application.Features.Adaptation.Commands.ResetAdaptation;
using QuizFactory.Application.Features.Adaptation.Queries.GetAdaptation;

namespace QuizFactory.Api.Controllers;

/// <summary>
/// Стартовая сложность и история анонимного игрока
/// </summary>
[ApiController]
[Route("adaptation")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
public sealed class AdaptationController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Возвращает состояние адаптации игрока
    /// </summary>
    [HttpGet]
    [ProducesResponseType<AdaptationDto>(StatusCodes.Status200OK)]
    public Task<AdaptationDto> Get([FromHeader(Name = PlayerHeader.Name)] string? playerId, CancellationToken token) =>
        sender.Send(new GetAdaptationQuery(PlayerHeader.Parse(playerId)), token);

    /// <summary>
    /// Сбрасывает сложность и историю игрока
    /// </summary>
    [HttpDelete]
    [ProducesResponseType<AdaptationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<AdaptationDto> Reset([FromHeader(Name = PlayerHeader.Name)] string? playerId, CancellationToken token) =>
        sender.Send(new ResetAdaptationCommand(PlayerHeader.Parse(playerId)), token);
}
