using QuizFactory.Domain.Enums;
using QuizFactory.Domain.Exceptions;
using QuizFactory.Domain.ValueObjects;
using System.Text.RegularExpressions;

namespace QuizFactory.Domain.Entities;

/// <summary>
/// Редактируемая викторина с проверенным пулом вопросов
/// </summary>
public sealed class Quiz : AggregateRoot
{
    /// <summary>
    /// Частые служебные слова, не раскрывающие ответ
    /// </summary>
    private static readonly HashSet<string> AnswerStopWords =
    [
        "about", "above", "after", "again", "also", "because", "been", "before", "being", "below", "between", "both", "could", "does", "doing",
        "during", "each", "from", "have", "having", "here", "into", "more", "most", "only", "other", "over", "same", "should", "some", "such",
        "than", "that", "their", "them", "then", "there", "these", "they", "this", "those", "through", "under", "until", "very", "were", "what",
        "when", "where", "which", "while", "whom", "whose", "will", "with", "without", "would", "your",
        "более", "будет", "были", "было", "быть", "вместо", "даже", "если", "зачем", "когда", "какая", "какие", "какой", "который", "либо",
        "между", "может", "после", "потому", "почему", "перед", "среди", "также", "только", "через", "чтобы", "этого", "этой", "этот"
    ];

    /// <summary>
    /// Вопросы, принадлежащие викторине
    /// </summary>
    private readonly List<Question> _questions = [];

    /// <summary>
    /// Идентификатор задания генерации
    /// </summary>
    public Guid? GenerationJobId { get; private set; }

    /// <summary>
    /// Тема викторины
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
    /// Восстанавливает сохранённый пул и редакторский статус
    /// </summary>
    public Quiz(Guid id, SourceSnapshot source, QuizKind kind, QuizStatus status, long version, IEnumerable<Question> questions) : base(id, version)
    {
        TopicId = source.TopicId;
        SourceSnapshotId = source.Id;
        Kind = kind;
        Status = status;
        _questions.AddRange(questions);
    }

    /// <summary>
    /// Создаёт черновик с проверенным пулом
    /// </summary>
    public Quiz(SourceSnapshot source, QuizKind kind, IEnumerable<QuestionContent> questions, Guid? generationJobId = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(questions);
        var pool = questions.ToArray();
        ValidatePool(source, kind, pool);

        TopicId = source.TopicId;
        SourceSnapshotId = source.Id;
        Kind = kind;
        GenerationJobId = generationJobId;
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
        if (content with { Text = question.Content.Text, Options = question.Content.Options } != question.Content)
            throw new ArgumentException("Only the question text and answer options can be edited.", nameof(content));

        ValidateQuestion(source, content);
        if (question.Content with { Options = content.Options } == content && question.Content.Options.SequenceEqual(content.Options))
            return;

        if (content.Mechanic != Mechanic.TrueFalse && !AnswerOption.HaveDistinctWordSets(content.Options))
            throw new ArgumentException("Answer options must use different sets of words, including when reordered.");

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
        var enabledQuestions = _questions.Count(question => question.IsEnabled);
        if (enabledQuestions < Attempt.QuestionLimit)
            throw new InsufficientEnabledQuestionsException(Attempt.QuestionLimit, enabledQuestions);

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
        if (kind == QuizKind.PictureGuess ? pool.Length is < 4 or > 6 : pool.Length != 6)
            throw new ArgumentException("Picture Guess requires four to six questions. Other quizzes require six.", nameof(pool));
        foreach (var question in pool)
            ValidateQuestion(source, question);

        if (Enumerable.Range(1, 3).Any(level => pool.Count(item => item.Difficulty == level) != (pool.Length + 3 - level) / 3))
            throw new ArgumentException("Invalid distribution of difficulty levels.", nameof(pool));
        var images = pool.Where(item => item.ImageId.HasValue).Select(item => item.ImageId).ToArray();
        if (images.Distinct().Count() != images.Length)
            throw new ArgumentException("Each image must be used only once per quiz.", nameof(pool));
        var statements = pool.Where(item => item.Mechanic == Mechanic.TrueFalse).ToArray();
        if (statements.Count(item => item.Options[0].IsCorrect) * 2 != statements.Length)
            throw new ArgumentException("Use equal numbers of true and false statements.", nameof(pool));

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
    public static void ValidateQuestion(SourceSnapshot source, QuestionContent question)
    {
        ArgumentNullException.ThrowIfNull(question);
        ArgumentException.ThrowIfNullOrWhiteSpace(question.Text);
        ArgumentException.ThrowIfNullOrWhiteSpace(question.EvidenceQuote);
        if (question.Difficulty is < 1 or > 3 || !Enum.IsDefined(question.Mechanic))
            throw new ArgumentException("Invalid question difficulty or mechanic.", nameof(question));

        var optionCount = question.Mechanic == Mechanic.TrueFalse ? 2 : 4;
        if (question.Options.IsDefaultOrEmpty || question.Options.Length != optionCount ||
            question.Options.Any(option => string.IsNullOrWhiteSpace(option.Text)) || question.Options.Count(option => option.IsCorrect) != 1 ||
            question.Options.Select(option => Normalize(option.Text)).Distinct(StringComparer.OrdinalIgnoreCase).Count() != optionCount)
            throw new ArgumentException("Options must be unique with exactly one correct answer.", nameof(question.Options));

        var fragment = source.Fragments.SingleOrDefault(item => item.Id == question.FragmentId)
            ?? throw new ArgumentException("Unknown source fragment.");
        if (question.Mechanic == Mechanic.TrueFalse)
        {
            if (question.Options[0].Text != "True" || question.Options[1].Text != "False")
                throw new ArgumentException("Expected True and False options.", nameof(question.Options));
        }
        else
        {
            var answerWords = SignificantWords(question.Options.Single(item => item.IsCorrect).Text).ToHashSet(StringComparer.Ordinal);
            var threshold = answerWords.Count <= 2 ? 1 : question.Mechanic == Mechanic.ImageReveal ? 2 : 3;
            var leakedWords = SignificantWords(question.Text).Intersect(answerWords, StringComparer.Ordinal).ToArray();
            if (leakedWords.Length >= threshold)
                throw new AnswerLeakException(leakedWords);
        }

        if (question.Mechanic == Mechanic.ImageReveal)
        {
            var image = source.GetUsableImages().SingleOrDefault(item => item.Id == question.ImageId);
            if (image is null || image.Description != question.EvidenceQuote)
                throw new ArgumentException("Expected the original image description.");
        }
        else if (question.ImageId.HasValue || !ContainsQuote(fragment.Text, question.EvidenceQuote))
            throw new ArgumentException("Expected a verbatim fragment quote without an image.");
    }

    /// <summary>
    /// Выделяет целые слова из четырёх и более букв без учёта регистра и служебных слов
    /// </summary>
    private static IEnumerable<string> SignificantWords(string text) =>
        Regex.Matches(text.ToLowerInvariant(), @"(?<![\p{L}\p{M}\p{N}])(?:\p{L}\p{M}*){4,}(?![\p{L}\p{M}\p{N}])")
            .Select(match => match.Value).Where(word => !AnswerStopWords.Contains(word));

    /// <summary>
    /// Проверяет цитату с нормализацией только пробельных символов
    /// </summary>
    public static bool ContainsQuote(string text, string quote, StringComparison comparison = StringComparison.Ordinal) =>
        !string.IsNullOrWhiteSpace(quote) && Normalize(text).Contains(Normalize(quote), comparison);

    /// <summary>
    /// Сводит пробельные последовательности к одному пробелу
    /// </summary>
    private static string Normalize(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
