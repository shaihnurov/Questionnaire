namespace QuizFactory.Domain.Entities;

/// <summary>
/// Корень агрегата с версией для проверки конкурентных изменений
/// </summary>
public abstract class AggregateRoot
{
    /// <summary>
    /// Идентификатор агрегата
    /// </summary>
    public Guid Id { get; protected init; } = Guid.NewGuid();

    /// <summary>
    /// Версия агрегата
    /// </summary>
    public long Version { get; private set; }

    /// <summary>
    /// Создаёт агрегат с новым идентификатором
    /// </summary>
    protected AggregateRoot() { }

    /// <summary>
    /// Восстанавливает идентификатор и версию сохранённого агрегата
    /// </summary>
    protected AggregateRoot(Guid id, long version) => (Id, Version) = (id, version);

    /// <summary>
    /// Отмечает изменение агрегата или его дочерней сущности
    /// </summary>
    protected void Touch() => Version++;
}
