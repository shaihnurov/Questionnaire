using QuizFactory.Domain.Enums;

namespace QuizFactory.Domain.Entities;

/// <summary>
/// Стартовая сложность анонимного игрока и её история
/// </summary>
public sealed class PlayerAdaptation : AggregateRoot
{
    /// <summary>
    /// События изменения сложности игрока
    /// </summary>
    private readonly List<AdaptationEvent> _events = [];

    /// <summary>
    /// Стартовая сложность для новой попытки
    /// </summary>
    public int StartingDifficulty { get; private set; } = 2;

    /// <summary>
    /// История адаптации игрока
    /// </summary>
    public IReadOnlyCollection<AdaptationEvent> Events => _events.AsReadOnly();

    /// <summary>
    /// Восстанавливает состояние из базы
    /// </summary>
    private PlayerAdaptation() { }

    /// <summary>
    /// Создаёт состояние для идентификатора анонимного игрока
    /// </summary>
    public PlayerAdaptation(Guid playerId)
    {
        if (playerId == Guid.Empty)
            throw new ArgumentException("Требуется идентификатор игрока.", nameof(playerId));
        Id = playerId;
    }

    /// <summary>
    /// Применяет пороги сложности по результату завершённой попытки
    /// </summary>
    public void ApplyAttempt(Attempt attempt, DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        if (attempt.PlayerId != Id)
            throw new ArgumentException("Попытка принадлежит другому игроку.", nameof(attempt));
        var fraction = (decimal)attempt.Score / attempt.GetMaximumScore();
        if (fraction is > 0.4m and < 0.8m || _events.Any(item => item.SourceId == attempt.Id))
            return;

        var highScore = fraction >= 0.8m;
        var next = Math.Clamp(StartingDifficulty + (highScore ? 1 : -1), 1, 3);
        _events.Add(new AdaptationEvent(highScore ? AdaptationSignal.HighScore : AdaptationSignal.LowScore, AdaptationSourceType.Attempt, attempt.Id,
            StartingDifficulty, next, highScore ? "Результат попытки не ниже 80%." : "Результат попытки не выше 40%.", occurredAt));
        StartingDifficulty = next;
        Touch();
    }

    /// <summary>
    /// Возвращает стартовую сложность и очищает журнал игрока
    /// </summary>
    public void Reset()
    {
        if (StartingDifficulty == 2 && _events.Count == 0)
            return;

        StartingDifficulty = 2;
        _events.Clear();
        Touch();
    }
}
