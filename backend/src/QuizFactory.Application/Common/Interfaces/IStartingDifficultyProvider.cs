namespace QuizFactory.Application.Common.Interfaces;

/// <summary>
/// Источник стартовой сложности игрока
/// </summary>
public interface IStartingDifficultyProvider
{
    /// <summary>
    /// Возвращает стартовую сложность для новой попытки
    /// </summary>
    Task<int> GetAsync(Guid playerId, CancellationToken cancellationToken);
}
