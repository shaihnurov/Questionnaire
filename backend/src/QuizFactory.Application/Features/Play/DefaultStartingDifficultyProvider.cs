using QuizFactory.Application.Common.Interfaces;

namespace QuizFactory.Application.Features.Play;

/// <summary>
/// Возвращает общий стартовый уровень до подключения адаптации
/// </summary>
internal sealed class DefaultStartingDifficultyProvider : IStartingDifficultyProvider
{
    /// <inheritdoc/>
    public Task<int> GetAsync(Guid playerId, CancellationToken cancellationToken) => Task.FromResult(2);
}
