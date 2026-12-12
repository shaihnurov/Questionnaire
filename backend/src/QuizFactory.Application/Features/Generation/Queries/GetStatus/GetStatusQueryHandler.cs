using MediatR;

namespace QuizFactory.Application.Features.Generation.Queries.GetStatus;

/// <summary>
/// Проверка настроек
/// </summary>
internal sealed class GetStatusQueryHandler(GenerationStatusDto status) : IRequestHandler<GetStatusQuery, GenerationStatusDto>
{
    /// <inheritdoc/>
    public Task<GenerationStatusDto> Handle(GetStatusQuery request, CancellationToken token)
    {
        return Task.FromResult(status);
    }
}
