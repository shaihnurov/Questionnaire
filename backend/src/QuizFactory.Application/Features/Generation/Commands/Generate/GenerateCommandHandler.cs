using MediatR;
using QuizFactory.Domain.Entities;

namespace QuizFactory.Application.Features.Generation.Commands.Generate;

/// <summary>
/// Постановка темы в очередь
/// </summary>
internal sealed class GenerateCommandHandler(GenerationQueue queue) : IRequestHandler<GenerateCommand, QueuedJobDto>
{
    /// <inheritdoc/>
    public async Task<QueuedJobDto> Handle(GenerateCommand request, CancellationToken token)
    {
        return await queue.EnqueueAsync(new GenerationJob(request.Id), false, token);
    }
}
