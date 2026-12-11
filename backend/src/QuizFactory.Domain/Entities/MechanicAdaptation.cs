using QuizFactory.Domain.Enums;

namespace QuizFactory.Domain.Entities;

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
