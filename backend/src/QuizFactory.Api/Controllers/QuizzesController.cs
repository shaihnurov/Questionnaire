using MediatR;
using Microsoft.AspNetCore.Mvc;
using QuizFactory.Api.Errors;
using QuizFactory.Api.Request;
using QuizFactory.Application.Features.Quizzes;
using QuizFactory.Application.Features.Quizzes.Commands.MarkQuizReady;
using QuizFactory.Application.Features.Quizzes.Commands.SetQuizQuestionEnabled;
using QuizFactory.Application.Features.Quizzes.Commands.UpdateQuizQuestion;
using QuizFactory.Application.Features.Quizzes.Queries.GetQuiz;

namespace QuizFactory.Api.Controllers;

/// <summary>
/// Чтение и редактирование викторин
/// </summary>
[ApiController]
[Route("quizzes/{id:guid}")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
public sealed class QuizzesController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Возвращает викторину с вопросами и исходными материалами
    /// </summary>
    [HttpGet]
    [ProducesResponseType<QuizDetailsDto>(StatusCodes.Status200OK)]
    public Task<QuizDetailsDto> Get(Guid id, CancellationToken token) => sender.Send(new GetQuizQuery(id), token);

    /// <summary>
    /// Меняет текст вопроса и его варианты ответа
    /// </summary>
    [HttpPut("questions/{questionId:guid}")]
    [ProducesResponseType<QuizMutationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<QuizMutationDto> UpdateQuestion(Guid id, Guid questionId, UpdateQuizQuestionRequest request, CancellationToken token) =>
        sender.Send(new UpdateQuizQuestionCommand(id, questionId, request.Version, request.Text, request.Options), token);

    /// <summary>
    /// Исключает вопрос из будущих попыток
    /// </summary>
    [HttpPost("questions/{questionId:guid}/disable")]
    [ProducesResponseType<QuizMutationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<QuizMutationDto> DisableQuestion(Guid id, Guid questionId, QuizVersionRequest request, CancellationToken token) =>
        sender.Send(new SetQuizQuestionEnabledCommand(id, questionId, request.Version, false), token);

    /// <summary>
    /// Возвращает вопрос в будущие попытки
    /// </summary>
    [HttpPost("questions/{questionId:guid}/enable")]
    [ProducesResponseType<QuizMutationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<QuizMutationDto> EnableQuestion(Guid id, Guid questionId, QuizVersionRequest request, CancellationToken token) =>
        sender.Send(new SetQuizQuestionEnabledCommand(id, questionId, request.Version, true), token);

    /// <summary>
    /// Отмечает викторину готовой к публикации
    /// </summary>
    [HttpPost("ready")]
    [ProducesResponseType<QuizMutationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<QuizReadinessProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<QuizMutationDto> MarkReady(Guid id, QuizVersionRequest request, CancellationToken token) =>
        sender.Send(new MarkQuizReadyCommand(id, request.Version), token);
}
