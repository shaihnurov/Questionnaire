using QuizFactory.Application.Exceptions;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Domain.Exceptions;
using QuizFactory.Domain.ValueObjects;
using System.Collections.Immutable;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Собирает проверенные вопросы из основного и корректирующего ответов
/// </summary>
public sealed partial class QuizDraft(QuizContext context)
{
    /// <summary>
    /// Максимальная длина текстовой цитаты до и после сопоставления
    /// </summary>
    private const int MaxQuoteLength = 400;

    /// <summary>
    /// Выделяет числа, слова и границы предложений для проверки утверждений
    /// </summary>
    [GeneratedRegex(@"(?<number>(?:(?<![\p{L}\p{Nd}])[-+])?\p{Nd}+(?:[.,]\p{Nd}+)*)|\p{L}[\p{L}\p{M}]*|(?<end>[.!?。！？])")]
    private static partial Regex StatementTokensRegex();

    /// <summary>
    /// Выявляет ссылки, HTML-теги и элементы Markdown-разметки
    /// </summary>
    [GeneratedRegex(@"(?i)\w+://|www\.|<[^>]+>|\]\(|```|\*\*|__|^#{1,6}\s|\b[\w-]+\.(com|org|net|io|ru|edu)\b")]
    private static partial Regex InvalidTextRegex();

    /// <summary>
    /// Принятые вопросы по номерам позиций
    /// </summary>
    private readonly Dictionary<int, QuestionContent> questions = [];

    /// <summary>
    /// Причины повторной генерации по позициям
    /// </summary>
    public Dictionary<int, QuestionRejection> Errors { get; } = [];

    /// <summary>
    /// Число принятых исправлений цитат в последнем раунде
    /// </summary>
    public int RepairedQuoteCount { get; private set; }

    /// <summary>
    /// Разбирает ответ и сохраняет только прошедшие проверку позиции
    /// </summary>
    public void Accept(ModelResponse response, SourceSnapshot source, List<AcceptedQuestion> accepted, QuizContext? correction = null)
    {
        var requestContext = correction ?? context;
        var requested = requestContext.Slots.Where(item => !questions.ContainsKey(item.Slot)).ToArray();

        foreach (var slot in requested)
            Errors.Remove(slot.Slot);

        RepairedQuoteCount = 0;
        try
        {
            using var document = JsonDocument.Parse(response.UsedSchema ? response.Content : Unwrap(response.Content));
            var root = document.RootElement;
            Fields(root, "questions");
            var items = root.GetProperty("questions").EnumerateArray().ToArray();

            if (items.Length > 6 || items.Any(item => item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("slot", out var number)
                || number.ValueKind != JsonValueKind.Number || !number.TryGetInt32(out var value) || !requested.Any(slot => slot.Slot == value)))
                throw new GenerationException("Unexpected question count or slot.", "bad_slot");

            foreach (var slot in requested)
            {
                var matches = items.Where(item => item.GetProperty("slot").GetInt32() == slot.Slot).ToArray();
                if (matches.Length != 1)
                {
                    Errors[slot.Slot] = new("bad_slot", "Missing or repeated slot.");
                    continue;
                }
                try
                {
                    var question = Read(matches[0], slot, requestContext, out var quoteRepaired);
                    Quiz.ValidateQuestion(source, question);
                    var original = question.Mechanic == Mechanic.ImageReveal ? null
                        : accepted.Find(entry => entry.Mechanic != Mechanic.ImageReveal && entry.Text == question.Text);

                    if (original is not null)
                    {
                        var quiz = original.Kind == context.Kind ? "" : $" in {QuizContext.GetName(original.Kind)}";
                        Errors[slot.Slot] = new("duplicate_text", $"Duplicate of question {original.Slot}{quiz}. Write a question about a different fact.");
                        continue;
                    }

                    var normalizedQuote = EvidenceQuote.Normalize(question.EvidenceQuote);
                    var sameQuote = questions.FirstOrDefault(pair => EvidenceQuote.Normalize(pair.Value.EvidenceQuote) == normalizedQuote);

                    if (sameQuote.Key != 0)
                    {
                        Errors[slot.Slot] = new("duplicate_quote", $"Same evidence quote as question {sameQuote.Key}. Use a different sentence or fact.");
                        continue;
                    }

                    accepted.Add(new(context.Kind, slot.Slot, question.Mechanic, question.Text));
                    questions.Add(slot.Slot, question);

                    if (quoteRepaired)
                        RepairedQuoteCount++;
                }
                catch (Exception ex) when (IsInputError(ex))
                {
                    Errors[slot.Slot] = ex switch
                    {
                        GenerationException failure => new(failure.ReasonCode ?? "invalid_question_fields", failure.Message),
                        AnswerLeakException => new("answer_leak", ex.Message),
                        ArgumentException { ParamName: nameof(QuestionContent.Options) } => new("bad_options", ex.Message),
                        ArgumentException => new("invalid_question_content", ex.Message),
                        _ => new("invalid_question_fields", "Invalid question fields.")
                    };
                }
            }
        }
        catch (Exception ex) when (IsInputError(ex))
        {
            foreach (var slot in requested)
                Errors[slot.Slot] = ex is GenerationException failure ? new(failure.ReasonCode ?? "invalid_response", failure.Message)
                    : new("invalid_response", "Invalid JSON or response structure.");
        }
    }

    /// <summary>
    /// Выбирает материалы только для одной отклонённой позиции
    /// </summary>
    public QuizContext CorrectionContext(int slotNumber)
    {
        var slot = context.Slots.Single(item => item.Slot == slotNumber);
        if (slot.ImageNumber is int image)
            return new(context.Kind, [], [context.Images.Single(item => item.Number == image)], [slot]);

        var originalNumber = slot.AssignedFragmentNumber!.Value;
        var fragment = context.Fragments.MinBy(item =>
            (questions.Values.Count(question => question.FragmentId == item.Id), Math.Abs(item.Number - originalNumber), item.Number))!;

        return new(context.Kind, [fragment], [], [slot with { AssignedFragmentNumber = fragment.Number }]);
    }

    /// <summary>
    /// Классифицирует ошибки структуры и доменных проверок
    /// </summary>
    private static bool IsInputError(Exception error) =>
        error is JsonException or InvalidOperationException or FormatException or KeyNotFoundException or ArgumentException or GenerationException;

    /// <summary>
    /// Снимает только разрешённые внешние обёртки в режиме без схемы
    /// </summary>
    private static string Unwrap(string text)
    {
        text = text.Trim();
        var end = text.IndexOf("</think>", StringComparison.Ordinal);

        if (text.StartsWith("<think>", StringComparison.Ordinal) && end >= 0)
            text = text[(end + 8)..].Trim();

        var line = text.IndexOf('\n');
        if (text.StartsWith("```", StringComparison.Ordinal) && text.EndsWith("```", StringComparison.Ordinal) && line >= 3 && line < text.Length - 3)
        {
            var language = text[3..line].Trim();
            if (language.Length == 0 || language.Equals("json", StringComparison.OrdinalIgnoreCase))
                text = text[(line + 1)..^3].Trim();
        }

        return text;
    }

    /// <summary>
    /// Запрещает пропущенные, лишние и повторяющиеся поля
    /// </summary>
    private static void Fields(JsonElement item, params string[] names)
    {
        var properties = item.EnumerateObject().Select(property => property.Name).ToArray();
        if (properties.Length != names.Length || names.Except(properties).Any())
            throw new GenerationException("Missing, unexpected or duplicate fields.");
    }

    /// <summary>
    /// Проверяет текстовые поля модели
    /// </summary>
    private static string Text(JsonElement item, string name)
    {
        var value = item.GetProperty(name).GetString()?.Trim();

        if (string.IsNullOrEmpty(value) || InvalidTextRegex().IsMatch(value))
            throw new GenerationException($"Expected plain text without links in {name}.");

        return value;
    }

    /// <summary>
    /// Проверяет назначение и восстанавливает серверные данные
    /// </summary>
    private static QuestionContent Read(JsonElement item, QuestionSlot slot, QuizContext requestContext, out bool quoteRepaired)
    {
        quoteRepaired = false;
        var options = ReadOptions(item, slot);
        string[] fields = ["slot", "text", "mechanic", "difficulty"];

        if (slot.ImageNumber.HasValue)
            Fields(item, [.. fields, "imageNumber", "options"]);
        else if (slot.StatementIsTrue.HasValue)
            Fields(item, [.. fields, "fragmentNumber", "evidenceQuote"]);
        else
            Fields(item, [.. fields, "fragmentNumber", "evidenceQuote", "options"]);

        var difficulty = item.GetProperty("difficulty");
        var mechanic = item.GetProperty("mechanic");

        if (mechanic.ValueKind != JsonValueKind.String || mechanic.GetString() != slot.Mechanic
            || difficulty.ValueKind != JsonValueKind.Number || !difficulty.TryGetInt32(out var level) || level != slot.Difficulty)
            throw new GenerationException("Incorrect mechanic or difficulty.", "bad_slot");

        var text = Text(item, "text");
        Guid fragmentId;
        Guid? imageId = null;
        string quote;

        if (slot.ImageNumber is int number)
        {
            var imageNumber = item.GetProperty("imageNumber");

            if (imageNumber.ValueKind != JsonValueKind.Number || !imageNumber.TryGetInt32(out var assignedImage) || assignedImage != number)
                throw new GenerationException("The image does not match the assigned slot.", "bad_slot");

            var image = requestContext.Images.Single(entry => entry.Number == number);
            imageId = image.Image.Id;
            fragmentId = image.FragmentId;
            quote = image.Image.Description;
        }
        else
        {
            var rawQuote = item.GetProperty("evidenceQuote").GetString();

            CheckQuoteLength(rawQuote?.Length ?? 0);
            var normalizedQuote = EvidenceQuote.Normalize(Text(item, "evidenceQuote"));
            (fragmentId, quote, quoteRepaired) = FindEvidence(normalizedQuote, slot.AssignedFragmentNumber, requestContext.Fragments);
            CheckQuoteLength(quote.Length);

            if (slot.StatementIsTrue == false)
            {
                var normalizedText = EvidenceQuote.Normalize(text);
                var normalizedEvidence = EvidenceQuote.Normalize(quote);
                if (normalizedText.Contains(normalizedEvidence, StringComparison.OrdinalIgnoreCase)
                    || normalizedEvidence.Contains(normalizedText, StringComparison.OrdinalIgnoreCase))
                    throw new GenerationException("The false statement must change one key detail (name, number or date) of the original fact.", "false_statement_copy");
            }

            if (slot.StatementIsTrue.HasValue)
                ValidateStatementEntities(text, requestContext.Fragments);
        }

        return new QuestionContent(text, Enum.Parse<Mechanic>(slot.Mechanic), slot.Difficulty, fragmentId, quote, options, imageId);
    }

    /// <summary>
    /// Проверяет числа и слова с заглавной буквы по всему окну
    /// </summary>
    private static void ValidateStatementEntities(string text, SourceFragment[] fragments)
    {
        var sourceTokens = fragments.SelectMany(fragment => StatementTokensRegex().Matches(EvidenceQuote.Normalize(fragment.Text)))
            .Select(token => token.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var sentenceStart = true;

        foreach (Match token in StatementTokensRegex().Matches(EvidenceQuote.Normalize(text)))
        {
            if (token.Groups["end"].Success)
            {
                sentenceStart = true;
                continue;
            }

            if ((token.Groups["number"].Success || !sentenceStart && char.IsUpper(token.Value, 0)) && !sourceTokens.Contains(token.Value))
                throw new GenerationException("Use only names and numbers from the source and do not misspell names", "unknown_entity");

            sentenceStart = false;
        }
    }

    /// <summary>
    /// Ищет цитату в назначенном фрагменте и затем в остальных отрывках окна
    /// </summary>
    private static (Guid FragmentId, string Quote, bool Repaired) FindEvidence(string quote, int? assignedFragmentNumber, SourceFragment[] fragments)
    {
        foreach (var fragment in fragments.OrderByDescending(item => item.Number == assignedFragmentNumber))
            if (EvidenceQuote.FindIn(fragment.Text, quote) is string original)
                return (fragment.Id, original, false);

        const string message = "The evidence quote was not found in the supplied fragments.";
        const int minimumRepairLength = 25;

        if (quote.Length < minimumRepairLength)
            throw new GenerationException(message, "quote_not_found");

        var repairLimit = Math.Max(2, quote.Length / 20);
        var matches = fragments.SelectMany(fragment => EvidenceQuote.FindNearMatches(fragment, quote, repairLimit + 1)).ToArray();

        if (matches.Length > 0)
        {
            var best = matches.MinBy(match => (match.Distance, match.LengthDifference));
            if (best.Distance <= repairLimit && !matches.Any(match => match.Distance <= best.Distance + 1 && !best.IsSamePassage(match)))
                return (best.Fragment.Id, best.Read(), true);
        }

        throw new GenerationException(message, "quote_not_found");
    }

    /// <summary>
    /// Отклоняет цитату, превышающую ограничение на длину
    /// </summary>
    private static void CheckQuoteLength(int length)
    {
        if (length > MaxQuoteLength)
            throw new GenerationException("Quote only the single sentence that supports the fact.", "quote_too_long");
    }

    /// <summary>
    /// Читает варианты ответа или формирует их из назначения истинности
    /// </summary>
    private static ImmutableArray<AnswerOption> ReadOptions(JsonElement item, QuestionSlot slot)
    {
        if (slot.StatementIsTrue is bool truth)
            return [new("True", truth), new("False", !truth)];

        ImmutableArray<AnswerOption> options;

        try
        {
            options = [.. item.GetProperty("options").EnumerateArray().Select(option =>
            {
                Fields(option, "text", "isCorrect");
                return new AnswerOption(Text(option, "text"), option.GetProperty("isCorrect").GetBoolean());
            })];
        }
        catch (Exception ex) when (IsInputError(ex))
        {
            throw new GenerationException("Expected answer options with plain text and a boolean isCorrect field.", "bad_options");
        }

        if (!AnswerOption.HaveDistinctWordSets(options))
            throw new GenerationException("Answer options must use different sets of words, including when reordered.", "duplicate_options");

        return options;
    }

    /// <summary>
    /// Фиксирует порядок вариантов после успешной проверки
    /// </summary>
    public Quiz CreateQuiz(SourceSnapshot source, Guid jobId, Random random)
    {
        return new Quiz(source, context.Kind, context.Slots.Select(slot =>
        {
            var question = questions[slot.Slot];
            if (question.Mechanic == Mechanic.TrueFalse)
                return question;
            var options = question.Options.ToArray();
            random.Shuffle(options);
            return question with { Options = [.. options] };
        }), jobId);
    }
}