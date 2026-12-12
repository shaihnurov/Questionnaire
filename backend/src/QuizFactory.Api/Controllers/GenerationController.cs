using MediatR;
using Microsoft.AspNetCore.Mvc;
using QuizFactory.Application.Features.Generation;
using QuizFactory.Application.Features.Generation.Commands.Generate;
using QuizFactory.Application.Features.Generation.Commands.Retry;
using QuizFactory.Application.Features.Generation.Queries.GetJob;
using QuizFactory.Application.Features.Generation.Queries.GetStatus;

namespace QuizFactory.Api.Controllers;

/// <summary>
/// Управление генерацией викторин
/// </summary>
[ApiController]
public sealed class GenerationController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Ставит генерацию в очередь
    /// </summary>
    [HttpPost("topics/{id:guid}/generate")]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    [ProducesResponseType(typeof(ProblemDetails), 409)]
    [ProducesResponseType(typeof(ProblemDetails), 422)]
    [ProducesResponseType(typeof(ProblemDetails), 503)]
    [ProducesResponseType(typeof(QueuedJobDto), 202)]
    public async Task<IActionResult> Generate(Guid id, CancellationToken token)
    {
        var result = await sender.Send(new GenerateCommand(id), token);
        return Accepted($"/jobs/{result.JobId}", result);
    }

    /// <summary>
    /// Повторяет задание с первого этапа
    /// </summary>
    [HttpPost("jobs/{id:guid}/retry")]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    [ProducesResponseType(typeof(ProblemDetails), 409)]
    [ProducesResponseType(typeof(ProblemDetails), 422)]
    [ProducesResponseType(typeof(ProblemDetails), 503)]
    [ProducesResponseType(typeof(QueuedJobDto), 202)]
    public async Task<IActionResult> Retry(Guid id, CancellationToken token)
    {
        var result = await sender.Send(new RetryCommand(id), token);
        return Accepted($"/jobs/{result.JobId}", result);
    }

    /// <summary>
    /// Возвращает прогресс и ссылки на результат
    /// </summary>
    [HttpGet("jobs/{id:guid}")]
    [ProducesResponseType(typeof(GenerationJobDto), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 404)]
    public Task<GenerationJobDto> GetJob(Guid id, CancellationToken token) => sender.Send(new GetJobQuery(id), token);

    /// <summary>
    /// Проверяет настройки без обращения к модели
    /// </summary>
    [HttpGet("generation/status")]
    [ProducesResponseType(typeof(GenerationStatusDto), 200)]
    public Task<GenerationStatusDto> GetStatus(CancellationToken token) => sender.Send(new GetStatusQuery(), token);
}
