using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Domain.Services;

namespace QuizFactory.Application.Features.Adaptation;

/// <summary>
/// Читает стартовую сложность игрока перед новой попыткой
/// </summary>
internal sealed class PlayerStartingDifficultyProvider(IPlayerAdaptationRepository adaptations) : IStartingDifficultyProvider
{
    /// <inheritdoc/>
    public async Task<int> GetAsync(Guid playerId, CancellationToken cancellationToken) =>
        await adaptations.GetStartingDifficultyAsync(playerId, cancellationToken) ?? DifficultyRules.Initial;
}
