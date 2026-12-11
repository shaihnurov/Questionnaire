namespace QuizFactory.Domain;

/// <summary>
/// Сигнал, изменяющий состояние адаптации
/// </summary>
public enum AdaptationSignal { HighScore, LowScore, QuestionDisabled, QuizReady }

/// <summary>
/// Тип объекта, породившего сигнал
/// </summary>
public enum AdaptationSourceType { Attempt, Quiz, Question }

/// <summary>
/// Запись о применённом сигнале адаптации
/// </summary>
public sealed class AdaptationEvent
{
    /// <summary>
    /// Идентификатор события
    /// </summary>
    public Guid Id { get; private set; } = Guid.NewGuid();

    /// <summary>
    /// Сигнал адаптации
    /// </summary>
    public AdaptationSignal Signal { get; private set; }

    /// <summary>
    /// Тип источника сигнала
    /// </summary>
    public AdaptationSourceType SourceType { get; private set; }

    /// <summary>
    /// Идентификатор источника сигнала
    /// </summary>
    public Guid SourceId { get; private set; }

    /// <summary>
    /// Значение до сигнала
    /// </summary>
    public decimal OldValue { get; private set; }

    /// <summary>
    /// Значение после сигнала
    /// </summary>
    public decimal NewValue { get; private set; }

    /// <summary>
    /// Причина применения сигнала
    /// </summary>
    public string Reason { get; private set; } = null!;

    /// <summary>
    /// Время применения сигнала
    /// </summary>
    public DateTimeOffset OccurredAt { get; private set; }

    /// <summary>
    /// Механика для сигнала веса
    /// </summary>
    public Mechanic? Mechanic { get; private set; }

    /// <summary>
    /// Восстанавливает событие из базы
    /// </summary>
    private AdaptationEvent() { }

    /// <summary>
    /// Фиксирует результат применения сигнала
    /// </summary>
    internal AdaptationEvent(AdaptationSignal signal, AdaptationSourceType sourceType, Guid sourceId, decimal oldValue, decimal newValue,
        string reason, DateTimeOffset occurredAt, Mechanic? mechanic = null)
    {
        Signal = signal;
        SourceType = sourceType;
        SourceId = sourceId;
        OldValue = oldValue;
        NewValue = newValue;
        Reason = reason;
        OccurredAt = occurredAt.ToUniversalTime();
        Mechanic = mechanic;
    }
}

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

/// <summary>
/// Общие веса механик и журнал их изменения
/// </summary>
public sealed class MechanicAdaptation : AggregateRoot
{
    /// <summary>
    /// События применения сигналов весов
    /// </summary>
    private readonly List<AdaptationEvent> _events = [];

    /// <summary>
    /// Стабильный идентификатор общего состояния механик
    /// </summary>
    public static Guid StateId { get; } = Guid.Parse("9973adb5-10d5-47af-8022-89e39d47c20e");

    /// <summary>
    /// Вес выбора из нескольких вариантов
    /// </summary>
    public decimal MultipleChoiceWeight { get; private set; } = 1m;

    /// <summary>
    /// Вес вопроса «верно или неверно»
    /// </summary>
    public decimal TrueFalseWeight { get; private set; } = 1m;

    /// <summary>
    /// Вес угадывания изображения
    /// </summary>
    public decimal ImageRevealWeight { get; private set; } = 1m;

    /// <summary>
    /// История изменений и учёт применённых источников
    /// </summary>
    public IReadOnlyCollection<AdaptationEvent> Events => _events.AsReadOnly();

    /// <summary>
    /// Создаёт исходное состояние механик
    /// </summary>
    public MechanicAdaptation() => Id = StateId;

    /// <summary>
    /// Уменьшает вес при первом отключении вопроса после сброса
    /// </summary>
    public void ApplyQuestionDisabled(Quiz quiz, Guid questionId, DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(quiz);
        var question = quiz.FindQuestion(questionId);
        if (question.IsEnabled)
            throw new InvalidOperationException("Сигнал требует отключённого вопроса.");
        if (WasApplied(AdaptationSourceType.Question, questionId))
            return;

        ApplyWeight(question.Content.Mechanic, -0.1m, AdaptationSignal.QuestionDisabled, AdaptationSourceType.Question, questionId,
            "Редактор отключил вопрос.", occurredAt);
        Touch();
    }

    /// <summary>
    /// Увеличивает веса при первой готовности викторины после сброса
    /// </summary>
    public void ApplyQuizReady(Quiz quiz, DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(quiz);
        if (quiz.Status != QuizStatus.ReadyForPublication)
            throw new InvalidOperationException("Сигнал требует готовой викторины.");
        if (WasApplied(AdaptationSourceType.Quiz, quiz.Id))
            return;

        foreach (var mechanic in quiz.Questions.Select(question => question.Content.Mechanic).Distinct())
            ApplyWeight(mechanic, 0.1m, AdaptationSignal.QuizReady, AdaptationSourceType.Quiz, quiz.Id, "Редактор отметил викторину готовой.", occurredAt);
        Touch();
    }

    /// <summary>
    /// Восстанавливает веса и очищает журнал
    /// </summary>
    public void Reset()
    {
        if (_events.Count == 0)
            return;

        MultipleChoiceWeight = TrueFalseWeight = ImageRevealWeight = 1m;
        _events.Clear();
        Touch();
    }

    /// <summary>
    /// Проверяет, был ли источник учтён с момента сброса
    /// </summary>
    private bool WasApplied(AdaptationSourceType sourceType, Guid sourceId) =>
        _events.Any(item => item.SourceType == sourceType && item.SourceId == sourceId);

    /// <summary>
    /// Меняет вес и записывает потребление сигнала даже на границе диапазона
    /// </summary>
    private void ApplyWeight(Mechanic mechanic, decimal delta, AdaptationSignal signal, AdaptationSourceType sourceType, Guid sourceId,
        string reason, DateTimeOffset occurredAt)
    {
        var old = mechanic switch
        {
            Mechanic.MultipleChoice => MultipleChoiceWeight,
            Mechanic.TrueFalse => TrueFalseWeight,
            Mechanic.ImageReveal => ImageRevealWeight,
            _ => throw new ArgumentOutOfRangeException(nameof(mechanic))
        };
        var next = Math.Clamp(old + delta, 0.5m, 1.5m);
        switch (mechanic)
        {
            case Mechanic.MultipleChoice:
                MultipleChoiceWeight = next;
                break;
            case Mechanic.TrueFalse:
                TrueFalseWeight = next;
                break;
            case Mechanic.ImageReveal:
                ImageRevealWeight = next;
                break;
        }
        _events.Add(new AdaptationEvent(signal, sourceType, sourceId, old, next, reason, occurredAt, mechanic));
    }
}
