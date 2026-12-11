using QuizFactory.Domain.Enums;

namespace QuizFactory.Domain.Entities;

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
    /// Состояние выполнения задания
    /// </summary>
    public GenerationState State { get; private set; }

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
    /// Начинает генерацию с подготовки источников
    /// </summary>
    public void Start()
    {
        if (State != GenerationState.Pending)
            throw new InvalidOperationException("Запуск доступен только для ожидающего задания.");

        State = GenerationState.Running;
        Touch();
    }

    /// <summary>
    /// Проверяет снимок темы и наличие изображений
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

        Advance(GenerationStage.FetchingSources, GenerationStage.Generating);
    }

    /// <summary>
    /// Переводит задание на проверку
    /// </summary>
    public void Generated() => Advance(GenerationStage.Generating, GenerationStage.Validating);

    /// <summary>
    /// Переводит задание на запись викторин
    /// </summary>
    public void Validated() => Advance(GenerationStage.Validating, GenerationStage.Saving);

    /// <summary>
    /// Завершает задание после проверки полного набора викторин
    /// </summary>
    public void Complete(SourceSnapshot source, IEnumerable<Quiz> quizzes)
    {
        RequireStage(GenerationStage.Saving);

        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(quizzes);
        var batch = quizzes.ToArray();
        if (batch.Length != Enum.GetValues<QuizKind>().Length || batch.Select(quiz => quiz.Kind).Distinct().Count() != batch.Length ||
            batch.Any(quiz => quiz.TopicId != TopicId || quiz.SourceSnapshotId != source.Id || quiz.Status != QuizStatus.Draft))
            throw new ArgumentException("Требуется полный набор черновиков разных типов из снимка задания.", nameof(quizzes));

        State = GenerationState.Completed;
        Touch();
    }

    /// <summary>
    /// Записывает ошибку на текущем этапе
    /// </summary>
    public void Fail(string message)
    {
        RequireStage(Stage);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        Error = message;
        State = GenerationState.Failed;
        Touch();
    }

    /// <summary>
    /// Возвращает задание в очередь с первого этапа
    /// </summary>
    public void Retry()
    {
        if (State != GenerationState.Failed)
            throw new InvalidOperationException("Повтор доступен только для задания с ошибкой.");

        Error = null;
        Stage = GenerationStage.FetchingSources;
        State = GenerationState.Pending;
        Touch();
    }

    /// <summary>
    /// Проверяет текущий этап и переходит к следующему
    /// </summary>
    private void Advance(GenerationStage expected, GenerationStage next)
    {
        RequireStage(expected);
        Stage = next;
        Touch();
    }

    /// <summary>
    /// Защищает переходы от неверного порядка и повтора без снятия ошибки
    /// </summary>
    private void RequireStage(GenerationStage expected)
    {
        if (State != GenerationState.Running || Stage != expected)
            throw new InvalidOperationException("Действие недоступно на текущем этапе задания.");
    }
}
