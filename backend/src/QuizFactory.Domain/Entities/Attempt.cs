using QuizFactory.Domain.Enums;
using QuizFactory.Domain.Services;
using QuizFactory.Domain.ValueObjects;
using System.Collections.Immutable;

namespace QuizFactory.Domain.Entities;

/// <summary>
/// Игровая попытка с фиксированным содержимым и серверным счётом
/// </summary>
public sealed class Attempt : AggregateRoot
{
    /// <summary>
    /// Выдачи, принадлежащие попытке
    /// </summary>
    private readonly List<ServedQuestion> _served = [];

    /// <summary>
    /// Число вопросов в одной попытке
    /// </summary>
    public const int QuestionLimit = 4;

    /// <summary>
    /// Максимальное число дополнительных раскрытий
    /// </summary>
    public const int RevealLimit = 2;

    /// <summary>
    /// Идентификатор анонимного игрока
    /// </summary>
    public Guid PlayerId { get; private set; }

    /// <summary>
    /// Идентификатор викторины
    /// </summary>
    public Guid QuizId { get; private set; }

    /// <summary>
    /// Снимок доступных вопросов в исходном порядке
    /// </summary>
    public ImmutableArray<QuestionSnapshot> Pool { get; private set; } = [];

    /// <summary>
    /// Выданные вопросы и их ответы
    /// </summary>
    public IReadOnlyCollection<ServedQuestion> Served => [.. _served.OrderBy(question => question.Position)];

    /// <summary>
    /// Текущая целевая сложность
    /// </summary>
    public int TargetDifficulty { get; private set; }

    /// <summary>
    /// Суммарный счёт с нижней границей ноль
    /// </summary>
    public int Score { get; private set; }

    /// <summary>
    /// Признак завершения попытки
    /// </summary>
    public bool IsCompleted => _served.Count(question => question.AnswerIndex.HasValue) == QuestionLimit;

    /// <summary>
    /// Признак обработки результата для адаптации
    /// </summary>
    internal bool AdaptationProcessed { get; private set; }

    /// <summary>
    /// Восстанавливает попытку из базы
    /// </summary>
    private Attempt() { }

    /// <summary>
    /// Создаёт попытку с независимым снимком доступных вопросов
    /// </summary>
    public Attempt(Guid playerId, Quiz quiz, SourceSnapshot source, int startingDifficulty = DifficultyRules.Initial)
    {
        ArgumentNullException.ThrowIfNull(quiz);
        ArgumentNullException.ThrowIfNull(source);

        if (playerId == Guid.Empty)
            throw new ArgumentException("A player ID is required.", nameof(playerId));
        if (startingDifficulty is < DifficultyRules.Min or > DifficultyRules.Max)
            throw new ArgumentOutOfRangeException(nameof(startingDifficulty));
        if (quiz.Status != QuizStatus.ReadyForPublication)
            throw new InvalidOperationException("Only published quizzes can be played.");
        if (source.Id != quiz.SourceSnapshotId || source.TopicId != quiz.TopicId)
            throw new ArgumentException("The original quiz snapshot is required.", nameof(source));

        PlayerId = playerId;
        QuizId = quiz.Id;
        TargetDifficulty = startingDifficulty;
        Pool = [.. quiz.Questions.Where(question => question.IsEnabled).Select(question =>
        {
            var content = question.Content;
            return new QuestionSnapshot(question.Id, content.Text, content.Mechanic, content.Difficulty, content.Options, content.EvidenceQuote,
                source.Fragments.Single(fragment => fragment.Id == content.FragmentId), source.Images.SingleOrDefault(image => image.Id == content.ImageId));
        })];
    }

    /// <summary>
    /// Выбирает ближайший неиспользованный вопрос и фиксирует его выдачу
    /// </summary>
    public ServedQuestion ServeNext()
    {
        if (_served.Count == QuestionLimit || _served.Any(question => question.AnswerIndex is null))
            throw new InvalidOperationException("The next question is unavailable.");

        var question = Pool.Where(item => !_served.Any(served => served.QuestionId == item.QuestionId))
            .OrderBy(item => Math.Abs(item.Difficulty - TargetDifficulty)).ThenBy(item => item.Difficulty).First();

        var served = new ServedQuestion(_served.Count + 1, question, TargetDifficulty);

        _served.Add(served);
        Touch();

        return served;
    }

    /// <summary>
    /// Регистрирует раскрытие изображения до ответа
    /// </summary>
    public void RevealImage(Guid questionId)
    {
        var served = GetPendingQuestion(questionId);
        if (GetSnapshot(questionId).Mechanic != Mechanic.ImageReveal)
            throw new InvalidOperationException("Only image questions support reveals.");
        if (served.RevealCount >= RevealLimit)
            throw new InvalidOperationException("This question has no reveals left.");

        served.Reveal();
        Touch();
    }

    /// <summary>
    /// Принимает вариант ответа и начисляет баллы по снимку
    /// </summary>
    public int Answer(Guid questionId, int optionIndex)
    {
        var served = GetPendingQuestion(questionId);
        var question = GetSnapshot(questionId);

        if (optionIndex < 0 || optionIndex >= question.Options.Length)
            throw new ArgumentOutOfRangeException(nameof(optionIndex));

        var correct = question.Options[optionIndex].IsCorrect;
        var points = (question.Mechanic, correct) switch
        {
            (Mechanic.ImageReveal, true) => 150 - 50 * Math.Min(served.RevealCount, RevealLimit),
            (Mechanic.TrueFalse, false) => -50,
            (_, true) => 100,
            _ => 0
        };

        served.Answer(optionIndex, points);
        Score = Math.Max(0, _served.Sum(item => item.Points));
        TargetDifficulty = Math.Clamp(TargetDifficulty + (correct ? DifficultyRules.Step : -DifficultyRules.Step), DifficultyRules.Min, DifficultyRules.Max);

        Touch();
        return points;
    }

    /// <summary>
    /// Возвращает максимальный балл за выданные вопросы завершённой попытки
    /// </summary>
    public int GetMaximumScore()
    {
        if (!IsCompleted)
            throw new InvalidOperationException("The attempt is incomplete.");

        return _served.Sum(question => GetSnapshot(question.QuestionId).Mechanic == Mechanic.ImageReveal ? 150 : 100);
    }

    /// <summary>
    /// Отмечает результат как обработанный для адаптации
    /// </summary>
    internal void MarkAdaptationProcessed()
    {
        AdaptationProcessed = true;
        Touch();
    }

    /// <summary>
    /// Находит выданный вопрос без ответа
    /// </summary>
    private ServedQuestion GetPendingQuestion(Guid questionId) =>
        _served.SingleOrDefault(item => item.QuestionId == questionId && item.AnswerIndex is null)
        ?? throw new InvalidOperationException("This question cannot be answered or revealed now.");

    /// <summary>
    /// Находит содержимое вопроса в снимке попытки
    /// </summary>
    private QuestionSnapshot GetSnapshot(Guid questionId) => Pool.Single(item => item.QuestionId == questionId);
}
