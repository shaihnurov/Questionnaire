using QuizFactory.Domain.Enums;

namespace QuizFactory.Domain.Entities;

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
    /// Идентификатор попытки
    /// </summary>
    public Guid AttemptId { get; private set; }

    /// <summary>
    /// Тип пройденной викторины
    /// </summary>
    public QuizKind QuizKind { get; private set; }

    /// <summary>
    /// Название темы на момент завершения
    /// </summary>
    public string TopicTitle { get; private set; } = null!;

    /// <summary>
    /// Доля максимального результата в процентах
    /// </summary>
    public decimal ScorePercent { get; private set; }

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
    /// Восстанавливает событие из базы
    /// </summary>
    private AdaptationEvent() { }

    /// <summary>
    /// Фиксирует результат применения сигнала
    /// </summary>
    internal AdaptationEvent(AdaptationSignal signal, Guid attemptId, QuizKind quizKind, string topicTitle, decimal scorePercent,
        int oldValue, int newValue, string reason, DateTimeOffset occurredAt)
    {
        Signal = signal;
        AttemptId = attemptId;
        QuizKind = quizKind;
        TopicTitle = topicTitle;
        ScorePercent = scorePercent;
        OldValue = oldValue;
        NewValue = newValue;
        Reason = reason;
        OccurredAt = occurredAt.ToUniversalTime();
    }
}
