using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Domain.Entities;

/// <summary>
/// Выдача вопроса, раскрытия и принятый ответ
/// </summary>
public sealed class ServedQuestion
{
    /// <summary>
    /// Номер вопроса в попытке
    /// </summary>
    public int Position { get; private set; }

    /// <summary>
    /// Идентификатор вопроса в снимке
    /// </summary>
    public Guid QuestionId { get; private set; }

    /// <summary>
    /// Сложность, которую искал алгоритм
    /// </summary>
    public int TargetDifficulty { get; private set; }

    /// <summary>
    /// Сложность выбранного вопроса
    /// </summary>
    public int ServedDifficulty { get; private set; }

    /// <summary>
    /// Количество дополнительных раскрытий
    /// </summary>
    public int RevealCount { get; private set; }

    /// <summary>
    /// Индекс принятого ответа
    /// </summary>
    public int? AnswerIndex { get; private set; }

    /// <summary>
    /// Начисленные за ответ баллы
    /// </summary>
    public int Points { get; private set; }

    /// <summary>
    /// Восстанавливает выдачу из базы
    /// </summary>
    private ServedQuestion() { }

    /// <summary>
    /// Фиксирует выдачу вопроса
    /// </summary>
    internal ServedQuestion(int position, QuestionSnapshot question, int targetDifficulty)
    {
        Position = position;
        QuestionId = question.QuestionId;
        TargetDifficulty = targetDifficulty;
        ServedDifficulty = question.Difficulty;
    }

    /// <summary>
    /// Добавляет одно раскрытие изображения
    /// </summary>
    internal void Reveal() => RevealCount = checked(RevealCount + 1);

    /// <summary>
    /// Записывает принятый ответ и его стоимость
    /// </summary>
    internal void Answer(int index, int points) => (AnswerIndex, Points) = (index, points);
}
