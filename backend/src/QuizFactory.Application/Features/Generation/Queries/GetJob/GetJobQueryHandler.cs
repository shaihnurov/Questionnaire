using MediatR;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Application.Exceptions;

namespace QuizFactory.Application.Features.Generation.Queries.GetJob;

/// <summary>
/// Получение задания
/// </summary>
internal sealed class GetJobQueryHandler(IGenerationJobRepository jobs) : IRequestHandler<GetJobQuery, GenerationJobDto>
{
    /// <inheritdoc/>
    public async Task<GenerationJobDto> Handle(GetJobQuery request, CancellationToken token)
        => await jobs.ReadAsync(request.Id, null, token) ?? throw new QueueException(404, "job_not_found", "Job not found.");
}