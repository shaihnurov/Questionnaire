using MediatR;
using Microsoft.AspNetCore.Mvc;
using QuizFactory.Api.Headers;
using QuizFactory.Api.Request;
using QuizFactory.Application.Features.Play;
using QuizFactory.Application.Features.Play.Commands.AnswerAttemptQuestion;
using QuizFactory.Application.Features.Play.Commands.RevealAttemptQuestion;
using QuizFactory.Application.Features.Play.Queries.GetAttempt;
using QuizFactory.Application.Features.Play.Queries.GetAttemptResult;

namespace QuizFactory.Api.Controllers;

/// <summary>
/// Состояние, ответы и результаты попытки анонимного игрока
/// </summary>
[ApiController]
[Route("attempts/{id:guid}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public sealed class AttemptsController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Возвращает сохранённое состояние попытки
    /// </summary>
    [HttpGet]
    [ProducesResponseType<AttemptStateDto>(StatusCodes.Status200OK)]
    public Task<AttemptStateDto> Get(Guid id, [FromHeader(Name = PlayerHeader.Name)] string? playerId, CancellationToken token) =>
        sender.Send(new GetAttemptQuery(id, PlayerHeader.Parse(playerId)), token);

    /// <summary>
    /// Регистрирует дополнительное раскрытие изображения
    /// </summary>
    [HttpPost("reveal")]
    [ProducesResponseType<AttemptStateDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<AttemptStateDto> Reveal(Guid id, [FromHeader(Name = PlayerHeader.Name)] string? playerId, RevealRequest request, CancellationToken token) =>
        sender.Send(new RevealAttemptQuestionCommand(id, PlayerHeader.Parse(playerId), request.QuestionId, request.ExpectedRevealCount), token);

    /// <summary>
    /// Принимает ответ и возвращает разбор и новое состояние
    /// </summary>
    [HttpPost("answer")]
    [ProducesResponseType<AnswerResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<AnswerResponseDto> Answer(Guid id, [FromHeader(Name = PlayerHeader.Name)] string? playerId, AnswerRequest request, CancellationToken token) =>
        sender.Send(new AnswerAttemptQuestionCommand(id, PlayerHeader.Parse(playerId), request.QuestionId, request.OptionIndex), token);

    /// <summary>
    /// Возвращает результат завершённой попытки
    /// </summary>
    [HttpGet("result")]
    [ProducesResponseType<AttemptResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<AttemptResultDto> Result(Guid id, [FromHeader(Name = PlayerHeader.Name)] string? playerId, CancellationToken token) =>
        sender.Send(new GetAttemptResultQuery(id, PlayerHeader.Parse(playerId)), token);
}
