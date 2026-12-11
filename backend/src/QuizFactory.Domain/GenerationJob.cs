namespace QuizFactory.Domain;

/// <summary>
/// Этап выполнения генерации
/// </summary>
public enum GenerationStage { FetchingSources, Generating, Validating, Saving }

/// <summary>
/// Восстанавливаемое задание генерации по теме
/// </summary>
public sealed class GenerationJob : AggregateRoot
{
    /// <summary>
    /// Идентификатор темы
    /// </summary>
    public Guid TopicId { get; private set; }

    /// <summary>
    /// Текущий этап генерации
    /// </summary>
    public GenerationStage Stage { get; private set; }

    /// <summary>
    /// Последняя ошибка на текущем этапе
    /// </summary>
    public string? Error { get; private set; }

    /// <summary>
    /// Идентификатор подготовленного снимка источника
    /// </summary>
    public Guid? SourceSnapshotId { get; private set; }

    /// <summary>
    /// Сохранённый результат предыдущего этапа
    /// </summary>
    public string? Checkpoint { get; private set; }

    /// <summary>
    /// Признак успешного завершения
    /// </summary>
    public bool IsCompleted { get; private set; }

    /// <summary>
    /// Восстанавливает задание из базы
    /// </summary>
    private GenerationJob() { }

    /// <summary>
    /// Создаёт задание на этапе подготовки источников
    /// </summary>
    public GenerationJob(Guid topicId)
    {
        if (topicId == Guid.Empty)
            throw new ArgumentException("Требуется идентификатор темы.", nameof(topicId));
        TopicId = topicId;
    }

    /// <summary>
    /// Фиксирует снимок темы или ошибку подготовки изображений
    /// </summary>
    public void SourcesFetched(SourceSnapshot source)
    {
        RequireStage(GenerationStage.FetchingSources);
        ArgumentNullException.ThrowIfNull(source);
        if (source.TopicId != TopicId)
            throw new ArgumentException("Снимок относится к другой теме.", nameof(source));
        if (source.Images.IsEmpty)
        {
            Fail("В источнике нет изображений для викторины Picture Guess.");
            return;
        }

        SourceSnapshotId = source.Id;
        Stage = GenerationStage.Generating;
        Touch();
    }

    /// <summary>
    /// Сохраняет результат генерации и переводит задание на проверку
    /// </summary>
    public void Generated(string checkpoint) => Advance(GenerationStage.Generating, GenerationStage.Validating, checkpoint);

    /// <summary>
    /// Сохраняет проверенный результат перед записью викторин
    /// </summary>
    public void Validated(string checkpoint) => Advance(GenerationStage.Validating, GenerationStage.Saving, checkpoint);

    /// <summary>
    /// Завершает задание после проверки полного набора викторин
    /// </summary>
    public void Complete(IEnumerable<Quiz> quizzes)
    {
        RequireStage(GenerationStage.Saving);
        ArgumentNullException.ThrowIfNull(quizzes);
        var batch = quizzes.ToArray();
        if (batch.Length != Enum.GetValues<QuizKind>().Length || batch.Select(quiz => quiz.Kind).Distinct().Count() != batch.Length ||
            batch.Any(quiz => quiz.TopicId != TopicId || quiz.SourceSnapshotId != SourceSnapshotId || quiz.Status != QuizStatus.Draft))
            throw new ArgumentException("Требуется полный набор черновиков разных типов из снимка задания.", nameof(quizzes));

        IsCompleted = true;
        Touch();
    }

    /// <summary>
    /// Записывает ошибку, сохраняя этап и контрольную точку
    /// </summary>
    public void Fail(string message)
    {
        RequireStage(Stage);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        Error = message;
        Touch();
    }

    /// <summary>
    /// Снимает ошибку для повторного выполнения текущего этапа
    /// </summary>
    public void Retry()
    {
        if (IsCompleted || Error is null)
            throw new InvalidOperationException("Повтор доступен только для задания с ошибкой.");

        Error = null;
        Touch();
    }

    /// <summary>
    /// Проверяет этап и сохраняет контрольную точку
    /// </summary>
    private void Advance(GenerationStage expected, GenerationStage next, string checkpoint)
    {
        RequireStage(expected);
        ArgumentException.ThrowIfNullOrWhiteSpace(checkpoint);
        Checkpoint = checkpoint;
        Stage = next;
        Touch();
    }

    /// <summary>
    /// Защищает переходы от неверного порядка и повтора без снятия ошибки
    /// </summary>
    private void RequireStage(GenerationStage expected)
    {
        if (IsCompleted || Error is not null || Stage != expected)
            throw new InvalidOperationException("Действие недоступно на текущем этапе задания.");
    }
}
