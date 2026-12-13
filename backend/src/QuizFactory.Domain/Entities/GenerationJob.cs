using QuizFactory.Domain.Enums;
using QuizFactory.Domain.ValueObjects;
using System.Collections.Immutable;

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
    /// Несохранённые типы с причинами отказа
    /// </summary>
    public ImmutableArray<FailedQuiz> FailedQuizzes { get; private set; } = [];

    /// <summary>
    /// Состояние выполнения задания
    /// </summary>
    public GenerationState State { get; private set; }

    /// <summary>
    /// Количество ранее сохранённых квизов и новых основных ответов модели
    /// </summary>
    public int CompletedQuizzes { get; private set; }

    /// <summary>
    /// Момент постановки в очередь
    /// </summary>
    public DateTimeOffset QueuedAt { get; private set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Создаёт объект для EF
    /// </summary>
    private GenerationJob() { }

    /// <summary>
    /// Создаёт задание на этапе подготовки источников
    /// </summary>
    public GenerationJob(Guid topicId)
    {
        if (topicId == Guid.Empty)
            throw new ArgumentException("A topic ID is required.", nameof(topicId));
        TopicId = topicId;
    }

    /// <summary>
    /// Начинает генерацию с подготовки источников
    /// </summary>
    public void Start(int savedQuizzes = 0)
    {
        if (State != GenerationState.Pending)
            throw new InvalidOperationException("Only pending jobs can start.");

        CompletedQuizzes = savedQuizzes;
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
            throw new ArgumentException("The snapshot belongs to another topic.", nameof(source));
        if (source.GetUsableImages().Count() < 4)
        {
            Fail("Picture Guess requires at least four images.");
            return;
        }

        Advance(GenerationStage.FetchingSources, GenerationStage.Generating);
    }

    /// <summary>
    /// Учитывает очередной полученный ответ
    /// </summary>
    public void RecordQuiz()
    {
        RequireStage(GenerationStage.Generating);
        if (CompletedQuizzes >= Enum.GetValues<QuizKind>().Length)
            throw new InvalidOperationException("All quizzes have already been generated.");
        CompletedQuizzes++;
        Touch();
    }

    /// <summary>
    /// Переходит к проверке после получения всех ответов
    /// </summary>
    public void Generated()
    {
        if (CompletedQuizzes != Enum.GetValues<QuizKind>().Length)
            throw new InvalidOperationException("Missing quiz responses.");
        Advance(GenerationStage.Generating, GenerationStage.Validating);
    }

    /// <summary>
    /// Переводит задание на запись викторин
    /// </summary>
    public void Validated() => Advance(GenerationStage.Validating, GenerationStage.Saving);

    /// <summary>
    /// Завершает задание после проверки полного набора викторин
    /// </summary>
    public void Complete(SourceSnapshot source, IEnumerable<Quiz> quizzes)
    {
        RequireStage(Stage == GenerationStage.FetchingSources ? GenerationStage.FetchingSources : GenerationStage.Saving);

        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(quizzes);
        var batch = quizzes.ToArray();
        if (batch.Length != Enum.GetValues<QuizKind>().Length || !batch.Select(quiz => quiz.Kind).ToHashSet().SetEquals(Enum.GetValues<QuizKind>()) ||
            batch.Any(quiz => quiz.TopicId != TopicId || quiz.SourceSnapshotId != source.Id || quiz.GenerationJobId != Id))
            throw new ArgumentException("A complete set of quizzes from the job snapshot is required.", nameof(quizzes));

        Stage = GenerationStage.Saving;
        CompletedQuizzes = batch.Length;
        State = GenerationState.Completed;
        Touch();
    }

    /// <summary>
    /// Завершает частично выполненное задание после независимых записей
    /// </summary>
    public void FailQuizzes(ImmutableArray<FailedQuiz> failures, bool savingFailed)
    {
        RequireStage(GenerationStage.Saving);
        FailedQuizzes = failures;
        Stage = savingFailed ? GenerationStage.Saving : GenerationStage.Validating;
        Fail(savingFailed ? "One or more quizzes could not be saved." : "One or more quizzes did not pass validation.");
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
    public void Retry(int savedQuizzes = 0)
    {
        if (State != GenerationState.Failed)
            throw new InvalidOperationException("Only failed jobs can be retried.");

        QueuedAt = DateTimeOffset.UtcNow;
        Requeue(savedQuizzes);
    }

    /// <summary>
    /// Восстанавливает прерванное задание при старте
    /// </summary>
    public void Recover()
    {
        RequireStage(Stage);
        Requeue(0);
    }

    /// <summary>
    /// Сбрасывает состояние выполнения
    /// </summary>
    private void Requeue(int savedQuizzes)
    {
        CompletedQuizzes = savedQuizzes;
        Error = null;
        FailedQuizzes = [];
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
            throw new InvalidOperationException("This action is unavailable at the current stage.");
    }
}
