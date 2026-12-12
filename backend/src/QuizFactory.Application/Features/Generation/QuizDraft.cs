using System.Collections.Immutable;
using System.Text.Json;
using System.Text.RegularExpressions;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Собирает проверенные вопросы из основного и корректирующего ответов
/// </summary>
public sealed class QuizDraft(QuizContext context)
{
    /// <summary>
    /// Принятые вопросы по номерам позиций
    /// </summary>
    private readonly Dictionary<int, QuestionContent> questions = [];

    /// <summary>
    /// Причины повторной генерации по позициям
    /// </summary>
    public Dictionary<int, QuestionRejection> Errors { get; } = [];

    /// <summary>
    /// Разбирает ответ и сохраняет только прошедшие проверку позиции
    /// </summary>
    public void Accept(ModelResponse response, SourceSnapshot source, Dictionary<string, AcceptedQuestion> accepted)
    {
        var requested = context.Slots.Where(item => !questions.ContainsKey(item.Slot)).ToArray();
        Errors.Clear();
        try
        {
            using var document = JsonDocument.Parse(response.UsedSchema ? response.Content : Unwrap(response.Content));
            var root = document.RootElement;
            Fields(root, "questions");
            var items = root.GetProperty("questions").EnumerateArray().ToArray();
            if (items.Length is < 1 or > 6 || items.Any(item => !requested.Any(slot => slot.Slot == item.GetProperty("slot").GetInt32())))
                throw new GenerationException("Unexpected question count or slot.");
            foreach (var slot in requested)
            {
                var matches = items.Where(item => item.GetProperty("slot").GetInt32() == slot.Slot).ToArray();
                if (matches.Length != 1)
                {
                    Errors[slot.Slot] = new("missing_or_repeated_slot", "Missing or repeated slot.");
                    continue;
                }
                try
                {
                    var question = Read(matches[0], slot);
                    Quiz.ValidateQuestion(source, question);
                    if (accepted.TryGetValue(question.Text, out var original))
                    {
                        var quiz = original.Kind == context.Kind ? "" : $" in {QuizContext.GetName(original.Kind)}";
                        Errors[slot.Slot] = new("duplicate_question", $"duplicate of question {original.Slot}{quiz}.",
                            $"Duplicate of slot {original.Slot}{quiz}: \"{question.Text}\". Write a question about a different fact from a different part of the material.");
                        continue;
                    }
                    var sameQuote = questions.FirstOrDefault(pair => Quiz.ContainsQuote(pair.Value.EvidenceQuote, question.EvidenceQuote)
                        && Quiz.ContainsQuote(question.EvidenceQuote, pair.Value.EvidenceQuote));
                    if (sameQuote.Key != 0)
                    {
                        Errors[slot.Slot] = new("duplicate_evidence", $"Same evidence quote as question {sameQuote.Key}. Use a different sentence or fact.");
                        continue;
                    }
                    accepted.Add(question.Text, new(context.Kind, slot.Slot, question.Text, question.EvidenceQuote));
                    questions.Add(slot.Slot, question);
                }
                catch (Exception ex) when (IsInputError(ex))
                {
                    Errors[slot.Slot] = ex switch
                    {
                        GenerationException failure => new(failure.ReasonCode ?? "invalid_question_fields", failure.Message),
                        ArgumentException => new("invalid_question_content", ex.Message),
                        _ => new("invalid_question_fields", "Invalid question fields.")
                    };
                }
            }
        }
        catch (Exception ex) when (IsInputError(ex))
        {
            foreach (var slot in requested)
                Errors[slot.Slot] = new("invalid_response", ex is GenerationException ? ex.Message : "Invalid JSON or response structure.");
        }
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
        if (string.IsNullOrEmpty(value) || Regex.IsMatch(value, @"(?i)\w+://|www\.|<[^>]+>|\]\(|```|\*\*|__|^#{1,6}\s|\b[\w-]+\.(com|org|net|io|ru|edu)\b"))
            throw new GenerationException($"Expected plain text without links in {name}.");
        return value;
    }

    /// <summary>
    /// Проверяет назначение и восстанавливает серверные данные
    /// </summary>
    private QuestionContent Read(JsonElement item, QuestionSlot slot)
    {
        string[] fields = ["slot", "text", "mechanic", "difficulty"];
        if (slot.ImageNumber.HasValue)
            Fields(item, [.. fields, "imageNumber", "options"]);
        else if (slot.StatementIsTrue.HasValue)
            Fields(item, [.. fields, "fragmentNumber", "evidenceQuote"]);
        else
            Fields(item, [.. fields, "fragmentNumber", "evidenceQuote", "options"]);

        if (item.GetProperty("mechanic").GetString() != slot.Mechanic || item.GetProperty("difficulty").GetInt32() != slot.Difficulty)
            throw new GenerationException("Incorrect mechanic or difficulty.", "wrong_mechanic_or_difficulty");
        var text = Text(item, "text");
        Guid fragmentId;
        Guid? imageId = null;
        string quote;
        if (slot.ImageNumber is int number)
        {
            if (item.GetProperty("imageNumber").GetInt32() != number)
                throw new GenerationException("The image does not match the assigned slot.", "wrong_image");
            var image = context.Images.Single(entry => entry.Number == number);
            imageId = image.Image.Id;
            fragmentId = image.FragmentId;
            quote = image.Image.Description;
        }
        else
        {
            var fragmentNumber = item.GetProperty("fragmentNumber").GetInt32();
            if (fragmentNumber != slot.AssignedFragmentNumber)
                throw new GenerationException($"Use assignedFragmentNumber {slot.AssignedFragmentNumber} as fragmentNumber.", "wrong_fragment");
            var fragment = context.Fragments.Single(entry => entry.Number == fragmentNumber);
            quote = Text(item, "evidenceQuote");
            if (!Quiz.ContainsQuote(fragment.Text, quote))
                throw new GenerationException($"The evidence quote was not found in fragment {fragmentNumber}.", "evidence_not_found");
            if (slot.StatementIsTrue == false && (Quiz.ContainsQuote(text, quote, StringComparison.OrdinalIgnoreCase)
                || Quiz.ContainsQuote(quote, text, StringComparison.OrdinalIgnoreCase)))
                throw new GenerationException("The false statement must change one key detail (name, number or date) of the original fact.", "false_statement_copies_evidence");
            fragmentId = fragment.Id;
        }
        ImmutableArray<AnswerOption> options = slot.StatementIsTrue is bool truth
            ? [new("True", truth), new("False", !truth)]
            : [.. item.GetProperty("options").EnumerateArray().Select(option =>
            {
                Fields(option, "text", "isCorrect");
                return new AnswerOption(Text(option, "text"), option.GetProperty("isCorrect").GetBoolean());
            })];
        return new QuestionContent(text, Enum.Parse<Mechanic>(slot.Mechanic), slot.Difficulty, fragmentId, quote, options, imageId);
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
