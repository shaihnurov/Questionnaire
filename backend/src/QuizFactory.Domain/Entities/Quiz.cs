using QuizFactory.Domain.Enums;
using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Domain.Entities;

/// <summary>
/// Редактируемая викторина с проверенным пулом вопросов
/// </summary>
public sealed class Quiz : AggregateRoot
{
    /// <summary>
    /// Вопросы, принадлежащие викторине
    /// </summary>
    private readonly List<Question> _questions = [];

    /// <summary>
    /// Идентификатор темы
    /// </summary>
    public Guid TopicId { get; private set; }

    /// <summary>
    /// Идентификатор снимка источника
    /// </summary>
    public Guid SourceSnapshotId { get; private set; }

    /// <summary>
    /// Тип викторины
    /// </summary>
    public QuizKind Kind { get; private set; }

    /// <summary>
    /// Editorский статус
    /// </summary>
    public QuizStatus Status { get; private set; }

    /// <summary>
    /// Пул вопросов в порядке выдачи при прочих равных условиях
    /// </summary>
    public IReadOnlyCollection<Question> Questions => [.. _questions.OrderBy(question => question.Position)];

    /// <summary>
    /// Восстанавливает викторину из базы
    /// </summary>
    private Quiz() { }

    /// <summary>
    /// Создаёт черновик с проверенным пулом
    /// </summary>
    public Quiz(SourceSnapshot source, QuizKind kind, IEnumerable<QuestionContent> questions)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(questions);
        var pool = questions.ToArray();
        ValidatePool(source, kind, pool);

        TopicId = source.TopicId;
        SourceSnapshotId = source.Id;
        Kind = kind;
        _questions.AddRange(pool.Select((content, position) => new Question(position, content)));
    }

    /// <summary>
    /// Заменяет содержимое, сохраняя идентификатор и позицию вопроса
    /// </summary>
    public void EditQuestion(Guid questionId, SourceSnapshot source, QuestionContent content)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(content);
        if (source.Id != SourceSnapshotId || source.TopicId != TopicId)
            throw new ArgumentException("The question must reference the original quiz snapshot.", nameof(source));

        var question = FindQuestion(questionId);
        ValidatePool(source, Kind, [.. _questions.Select(item => item == question ? content : item.Content)]);
        if (question.Content with { Options = content.Options } == content && question.Content.Options.SequenceEqual(content.Options))
            return;

        question.ReplaceContent(content);
        MarkEdited();
    }

    /// <summary>
    /// Меняет доступность вопроса для новых попыток
    /// </summary>
    public void SetQuestionEnabled(Guid questionId, bool enabled)
    {
        var question = FindQuestion(questionId);
        if (question.IsEnabled == enabled)
            return;

        question.SetEnabled(enabled);
        MarkEdited();
    }

    /// <summary>
    /// Явно отмечает викторину готовой к публикации
    /// </summary>
    public void MarkReady()
    {
        if (Status == QuizStatus.ReadyForPublication)
            return;
        if (_questions.Count(question => question.IsEnabled) < Attempt.QuestionLimit)
            throw new InvalidOperationException("Publication requires at least four enabled questions.");

        Status = QuizStatus.ReadyForPublication;
        Touch();
    }

    /// <summary>
    /// Находит вопрос по идентификатору внутри викторины
    /// </summary>
    public Question FindQuestion(Guid id) =>
        _questions.SingleOrDefault(question => question.Id == id) ?? throw new ArgumentException("The question does not belong to this quiz.", nameof(id));

    /// <summary>
    /// Фиксирует изменение содержимого или доступности
    /// </summary>
    private void MarkEdited()
    {
        Status = QuizStatus.Editing;
        Touch();
    }

    /// <summary>
    /// Проверяет вопросы, состав механик и распределение сложностей
    /// </summary>
    private static void ValidatePool(SourceSnapshot source, QuizKind kind, QuestionContent[] pool)
    {
        if (pool.Length != 6)
            throw new ArgumentException("The pool must contain six questions.", nameof(pool));
        foreach (var question in pool)
            ValidateQuestion(source, question);

        if (pool.GroupBy(item => item.Difficulty).Count(group => group.Count() == 2) != 3)
            throw new ArgumentException("Two questions per difficulty level are required.", nameof(pool));

        var mechanics = pool.Select(question => question.Mechanic).Distinct().ToArray();
        var allowed = kind switch
        {
            QuizKind.QuickFacts or QuizKind.DeepDive => [Mechanic.MultipleChoice],
            QuizKind.TrueOrFalse => [Mechanic.TrueFalse],
            QuizKind.PictureGuess => [Mechanic.ImageReveal],
            QuizKind.MixedChallenge => Enum.GetValues<Mechanic>(),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        if (mechanics.Length != allowed.Length || mechanics.Except(allowed).Any())
            throw new ArgumentException("Question mechanics do not match the quiz type.", nameof(pool));
        if (kind == QuizKind.MixedChallenge && pool.GroupBy(question => question.Mechanic).Any(group => group.Count() != 2))
            throw new ArgumentException("Mixed Challenge requires two questions per mechanic.", nameof(pool));
    }

    /// <summary>
    /// Проверяет варианты ответа, цитату и изображение вопроса
    /// </summary>
    private static void ValidateQuestion(SourceSnapshot source, QuestionContent question)
    {
        ArgumentNullException.ThrowIfNull(question);
        ArgumentException.ThrowIfNullOrWhiteSpace(question.Text);
        ArgumentException.ThrowIfNullOrWhiteSpace(question.EvidenceQuote);
        if (question.Difficulty is < 1 or > 3 || !Enum.IsDefined(question.Mechanic))
            throw new ArgumentException("Invalid question difficulty or mechanic.", nameof(question));

        var optionCount = question.Mechanic == Mechanic.TrueFalse ? 2 : 4;
        if (question.Options.IsDefaultOrEmpty || question.Options.Length != optionCount ||
            question.Options.Any(option => string.IsNullOrWhiteSpace(option.Text)) || question.Options.Count(option => option.IsCorrect) != 1 ||
            question.Options.Select(option => option.Text.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != optionCount)
            throw new ArgumentException("Options must be unique with exactly one correct answer.", nameof(question));

        if (!source.Fragments.Any(fragment => fragment.Id == question.FragmentId && fragment.Text.Contains(question.EvidenceQuote, StringComparison.Ordinal)))
            throw new ArgumentException("The evidence quote must appear verbatim in the specified fragment.", nameof(question));

        if (question.Mechanic == Mechanic.ImageReveal ? !source.Images.Any(image => image.Id == question.ImageId) : question.ImageId.HasValue)
            throw new ArgumentException("Only ImageReveal can use an image from the snapshot.", nameof(question));
    }
}
