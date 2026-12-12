using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Domain.Entities;

/// <summary>
/// Вопрос в пуле викторины
/// </summary>
public sealed class Question
{
    /// <summary>
    /// Стабильный идентификатор вопроса
    /// </summary>
    public Guid Id { get; private set; } = Guid.NewGuid();

    /// <summary>
    /// Порядок в пуле
    /// </summary>
    public int Position { get; private set; }

    /// <summary>
    /// Проверенное содержимое вопроса
    /// </summary>
    public QuestionContent Content { get; private set; } = null!;

    /// <summary>
    /// Доступность для новых попыток
    /// </summary>
    public bool IsEnabled { get; private set; } = true;

    /// <summary>
    /// Восстанавливает вопрос из базы
    /// </summary>
    private Question() { }

    /// <summary>
    /// Восстанавливает сохранённый вопрос и его доступность
    /// </summary>
    public Question(Guid id, int position, QuestionContent content, bool isEnabled) =>
        (Id, Position, Content, IsEnabled) = (id, position, content, isEnabled);

    /// <summary>
    /// Создаёт вопрос с заданной позицией
    /// </summary>
    internal Question(int position, QuestionContent content) => (Position, Content) = (position, content);

    /// <summary>
    /// Обновляет содержимое после проверки агрегатом
    /// </summary>
    internal void ReplaceContent(QuestionContent content) => Content = content;

    /// <summary>
    /// Меняет доступность после проверки агрегатом
    /// </summary>
    internal void SetEnabled(bool enabled) => IsEnabled = enabled;
}
