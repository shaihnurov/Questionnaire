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
