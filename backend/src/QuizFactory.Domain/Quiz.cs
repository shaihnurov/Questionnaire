using System.Collections.Immutable;

namespace QuizFactory.Domain;

/// <summary>
/// Тип викторины в наборе генерации
/// </summary>
public enum QuizKind { QuickFacts, TrueOrFalse, PictureGuess, DeepDive, MixedChallenge }

/// <summary>
/// Состояние редакторской проверки
/// </summary>
public enum QuizStatus { Draft, Editing, ReadyForPublication }

/// <summary>
/// Механика вопроса
/// </summary>
public enum Mechanic { MultipleChoice, TrueFalse, ImageReveal }

/// <summary>
/// Вариант ответа с отметкой правильности
/// </summary>
public sealed record AnswerOption(string Text, bool IsCorrect);

/// <summary>
/// Содержимое вопроса, проверяемое по снимку источника
/// </summary>
public sealed record QuestionContent(string Text, Mechanic Mechanic, int Difficulty, Guid FragmentId, string EvidenceQuote,
    ImmutableArray<AnswerOption> Options, Guid? ImageId = null);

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
    /// Редакторский статус
    /// </summary>
    public QuizStatus Status { get; private set; }

    /// <summary>
    /// Пул вопросов в порядке выдачи при прочих равных условиях
    /// </summary>
    public IReadOnlyCollection<Question> Questions => _questions.OrderBy(question => question.Position).ToArray();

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
            throw new ArgumentException("Вопрос должен ссылаться на исходный снимок викторины.", nameof(source));

        var question = FindQuestion(questionId);
        ValidatePool(source, Kind, _questions.Select(item => item == question ? content : item.Content).ToArray());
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
            throw new InvalidOperationException("Для публикации нужны как минимум четыре доступных вопроса.");

        Status = QuizStatus.ReadyForPublication;
        Touch();
    }

    /// <summary>
    /// Находит вопрос по идентификатору внутри викторины
    /// </summary>
    public Question FindQuestion(Guid id) =>
        _questions.SingleOrDefault(question => question.Id == id) ?? throw new ArgumentException("Вопрос не входит в викторину.", nameof(id));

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
            throw new ArgumentException("Пул должен содержать шесть вопросов.", nameof(pool));
        foreach (var question in pool)
            ValidateQuestion(source, question);

        if (pool.GroupBy(item => item.Difficulty).Count(group => group.Count() == 2) != 3)
            throw new ArgumentException("Нужно по два вопроса каждого уровня сложности.", nameof(pool));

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
            throw new ArgumentException("Механики вопросов не соответствуют типу викторины.", nameof(pool));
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
            throw new ArgumentException("Некорректная сложность или механика вопроса.", nameof(question));

        var optionCount = question.Mechanic == Mechanic.TrueFalse ? 2 : 4;
        if (question.Options.IsDefaultOrEmpty || question.Options.Length != optionCount ||
            question.Options.Any(option => string.IsNullOrWhiteSpace(option.Text)) || question.Options.Count(option => option.IsCorrect) != 1 ||
            question.Options.Select(option => option.Text.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != optionCount)
            throw new ArgumentException("Нужны уникальные варианты ответа и ровно один правильный ответ.", nameof(question));

        if (!source.Fragments.Any(fragment => fragment.Id == question.FragmentId && fragment.Text.Contains(question.EvidenceQuote, StringComparison.Ordinal)))
            throw new ArgumentException("Цитата должна дословно встречаться в указанном фрагменте.", nameof(question));

        if (question.Mechanic == Mechanic.ImageReveal ? !source.Images.Any(image => image.Id == question.ImageId) : question.ImageId.HasValue)
            throw new ArgumentException("Изображение можно выбрать из снимка источника только для ImageReveal.", nameof(question));
    }
}
