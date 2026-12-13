using MediatR;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Application.Exceptions;
using QuizFactory.Domain.Enums;

namespace QuizFactory.Application.Features.Adaptation.Commands.ResetAdaptation;

/// <summary>
/// Сбрасывает сложность и историю игрока
/// </summary>
internal sealed class ResetAdaptationHandler(IPlayerAdaptationRepository adaptations) : IRequestHandler<ResetAdaptationCommand, AdaptationDto>
{
    /// <inheritdoc/>
    public async Task<AdaptationDto> Handle(ResetAdaptationCommand request, CancellationToken cancellationToken)
    {
        for (var write = 0; write < 2; write++)
        {
            var adaptation = await adaptations.GetAsync(request.PlayerId, cancellationToken);
            if (adaptation is null)
                return AdaptationDto.Initial;

            adaptation.Reset();
            if (await adaptations.TrySaveChangesAsync(cancellationToken) == AdaptationWriteResult.Saved)
                return AdaptationDto.Initial;
        }

        throw PlayException.AdaptationConflict();
    }
}
