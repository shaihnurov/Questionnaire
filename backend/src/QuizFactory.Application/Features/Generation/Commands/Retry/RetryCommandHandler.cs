using MediatR;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Application.Exceptions;

namespace QuizFactory.Application.Features.Generation.Commands.Retry;

/// <summary>
/// Повтор неудачного задания
/// </summary>
internal sealed class RetryCommandHandler(GenerationQueue queue, IGenerationJobRepository jobs) : IRequestHandler<RetryCommand, QueuedJobDto>
{
    /// <inheritdoc/>
    public async Task<QueuedJobDto> Handle(RetryCommand request, CancellationToken token)
    {
        var job = await jobs.GetAsync(request.Id, token) ?? throw new QueueException(404, "job_not_found", "Job not found.");
        return await queue.EnqueueAsync(job, true, token);
    }
}