using MediatR;
using Microsoft.AspNetCore.Mvc;
using QuizFactory.Api.Headers;
using QuizFactory.Application.Features.Play;
using QuizFactory.Application.Features.Play.Commands.StartAttempt;
using QuizFactory.Application.Features.Play.Queries.ListPlayQuizzes;

namespace QuizFactory.Api.Controllers;

/// <summary>
/// Каталог готовых викторин и создание игровых попыток
/// </summary>
[ApiController]
[Route("play/quizzes")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
public sealed class PlayQuizzesController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Возвращает готовые викторины
    /// </summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PlayQuizDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<PlayQuizDto>> List([FromHeader(Name = PlayerHeader.Name)] string? playerId, CancellationToken token) =>
        sender.Send(new ListPlayQuizzesQuery(PlayerHeader.Parse(playerId)), token);

    /// <summary>
    /// Запускает попытку и возвращает первый вопрос
    /// </summary>
    [HttpPost("{id:guid}/attempts")]
    [ProducesResponseType<AttemptStateDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AttemptStateDto>> Start(Guid id, [FromHeader(Name = PlayerHeader.Name)] string? playerId, CancellationToken token)
    {
        var state = await sender.Send(new StartAttemptCommand(id, PlayerHeader.Parse(playerId)), token);
        return CreatedAtAction(nameof(AttemptsController.Get), "Attempts", new { id = state.AttemptId }, state);
    }
}
