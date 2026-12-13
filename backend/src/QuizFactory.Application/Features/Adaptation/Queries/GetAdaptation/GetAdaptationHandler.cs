using MediatR;
using QuizFactory.Application.Common.Interfaces.Repositories;

namespace QuizFactory.Application.Features.Adaptation.Queries.GetAdaptation;

/// <summary>
/// Читает состояние адаптации игрока
/// </summary>
internal sealed class GetAdaptationHandler(IPlayerAdaptationRepository adaptations) : IRequestHandler<GetAdaptationQuery, AdaptationDto>
{
    /// <inheritdoc/>
    public async Task<AdaptationDto> Handle(GetAdaptationQuery request, CancellationToken cancellationToken) =>
        await adaptations.GetSummaryAsync(request.PlayerId, cancellationToken) ?? AdaptationDto.Initial;
}
