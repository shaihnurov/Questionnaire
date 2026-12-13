using QuizFactory.Domain.Enums;
using QuizFactory.Domain.Services;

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
    public int StartingDifficulty { get; private set; } = DifficultyRules.Initial;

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
            throw new ArgumentException("A player ID is required.", nameof(playerId));
        Id = playerId;
    }

    /// <summary>
    /// Применяет пороги сложности по результату завершённой попытки
    /// </summary>
    public void ApplyAttempt(Attempt attempt, QuizKind quizKind, string topicTitle, DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        if (attempt.PlayerId != Id)
            throw new ArgumentException("The attempt belongs to another player.", nameof(attempt));

        if (attempt.AdaptationProcessed || _events.Any(item => item.AttemptId == attempt.Id))
            return;

        var scorePercent = 100m * attempt.Score / attempt.GetMaximumScore();
        var (signal, step) = scorePercent switch
        {
            >= DifficultyRules.UpPercent => (AdaptationSignal.HighScore, DifficultyRules.Step),
            <= DifficultyRules.DownPercent => (AdaptationSignal.LowScore, -DifficultyRules.Step),
            _ => (AdaptationSignal.NeutralScore, 0)
        };
        var next = Math.Clamp(StartingDifficulty + step, DifficultyRules.Min, DifficultyRules.Max);
        var reason = FormattableString.Invariant($"you scored {scorePercent:0.##}%");
        reason += (signal, next == StartingDifficulty) switch
        {
            (AdaptationSignal.NeutralScore, _) => ", within the range where difficulty stays the same",
            (AdaptationSignal.HighScore, true) => " and your starting difficulty is already at the maximum",
            (AdaptationSignal.LowScore, true) => " and your starting difficulty is already at the minimum",
            _ => ""
        };

        _events.Add(new AdaptationEvent(signal, attempt.Id, quizKind, topicTitle, scorePercent, StartingDifficulty, next, reason, occurredAt));
        StartingDifficulty = next;
        attempt.MarkAdaptationProcessed();
        Touch();
    }

    /// <summary>
    /// Возвращает стартовую сложность и очищает журнал игрока
    /// </summary>
    public void Reset()
    {
        if (StartingDifficulty == DifficultyRules.Initial && _events.Count == 0)
            return;

        StartingDifficulty = DifficultyRules.Initial;
        _events.Clear();
        Touch();
    }
}
