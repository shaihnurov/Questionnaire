using System.Text.Json;
using System.Text.Json.Nodes;
using QuizFactory.Application.Features.Generation;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Domain.ValueObjects;
using QuizFactory.Tests.Domain;

namespace QuizFactory.IntegrationTests.Generation;

/// <summary>
/// Проверка ответов модели и бюджета материалов
/// </summary>
public sealed class ValidationTests
{
    /// <summary>
    /// Проверяет адресное исправление без замены принятых вопросов
    /// </summary>
    [Theory]
    [InlineData("missing", "invalid_question_fields")]
    [InlineData("quote", "quote_not_found")]
    [InlineData("duplicate", "duplicate_options")]
    [InlineData("mechanic", "bad_slot")]
    [InlineData("correct", "bad_options")]
    [InlineData("leak", "answer_leak")]
    [InlineData("field", "invalid_question_fields")]
    [InlineData("slot", "bad_slot")]
    [InlineData("difficulty", "bad_slot")]
    [InlineData("json", "invalid_response")]
    [InlineData("image", "bad_slot")]
    [InlineData("repeated", "duplicate_text")]
    public async Task RepairsOnlyRejectedSlots(string defect, string code)
    {
        var (topic, source) = StubGenerator.CreateTopic();
        var kind = defect switch { "image" => QuizKind.PictureGuess, "repeated" => QuizKind.DeepDive, _ => QuizKind.QuickFacts };
        var random = new Random(12);
        var context = QuizContext.Create(source, kind, 8000, random);
        var generator = new StubGenerator { Defect = defect };
        var draft = new QuizDraft(context);
        List<AcceptedQuestion> accepted = [];
        if (defect == "repeated")
            accepted.Add(new(QuizKind.QuickFacts, 1, Mechanic.MultipleChoice, "QuickFacts question 1", "Example quote"));
        async Task GenerateAsync()
        {
            var prompt = QuestionPrompt.Build(topic.Title, "English", context, draft.Errors, accepted);
            draft.Accept(await generator.GenerateAsync(prompt, default), source, accepted);
        }
        await GenerateAsync();
        Assert.Equal(defect is "json" or "slot" ? 6 : 1, draft.Errors.Count);
        Assert.All(draft.Errors.Values, error => Assert.Equal(code, error.Code));
        if (defect == "repeated")
        {
            Assert.Equal("duplicate of question 1 in Quick Facts.", draft.Errors[1].Message);
            Assert.Contains("slot 1 in Quick Facts", draft.Errors[1].ModelReason);
        }
        generator.Defect = null;
        await GenerateAsync();
        Assert.Empty(draft.Errors);
        Assert.Equal(6, draft.CreateQuiz(source, Guid.NewGuid(), random).Questions.Count);
    }

    /// <summary>
    /// Разрешает только внешние обёртки ответа без схемы
    /// </summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task UnwrapsOnlyFallback(bool schema, bool success)
    {
        var (topic, source) = StubGenerator.CreateTopic();
        var context = QuizContext.Create(source, QuizKind.TrueOrFalse, 8000, new Random(5));
        Assert.Equal(3, context.Slots.Count(slot => slot.StatementIsTrue == true));
        var request = QuestionPrompt.Build(topic.Title, "English", context, [], []);
        var response = await new StubGenerator().GenerateAsync(request, default);
        foreach (var wrapped in new[] { $"<think>private</think>{response.Content}", $"```json\n{response.Content}\n```", $"<think>private</think>\n```\n{response.Content}\n```" })
        {
            var draft = new QuizDraft(context);
            draft.Accept(new ModelResponse(wrapped, "stop", schema), source, []);
            Assert.Equal(success, draft.Errors.Count == 0);
        }
        foreach (var prefix in new[] { "<think>", "Here is your JSON: " })
        {
            var draft = new QuizDraft(context);
            draft.Accept(new ModelResponse(prefix + response.Content, "stop", schema), source, []);
            Assert.NotEmpty(draft.Errors);
        }
    }

    /// <summary>
    /// Проверяет равномерное назначение по всему окну и повторный обход короткого окна
    /// </summary>
    [Fact]
    public void SpreadsTextSlotsAcrossWindow()
    {
        var (_, source) = StubGenerator.CreateTopic();
        var quick = QuizContext.Create(source, QuizKind.QuickFacts, 8000, new Random(5));
        Assert.Equal([1, 9, 17, 25, 33, 41], quick.Slots.Select(slot => slot.AssignedFragmentNumber));
        var mixed = QuizContext.Create(source, QuizKind.MixedChallenge, 8000, new Random(5));
        Assert.Equal([25, 31, null, 37, 43, null], mixed.Slots.Select(slot => slot.AssignedFragmentNumber));
        var (_, shortSource) = DomainFixture.CreateTopic();
        var shortWindow = QuizContext.Create(shortSource, QuizKind.QuickFacts, 8000, new Random(5));
        Assert.All(shortWindow.Slots, slot => Assert.Equal(1, slot.AssignedFragmentNumber));
    }

    /// <summary>
    /// Отклоняет повтор цитаты при другом тексте вопроса и принимает новую цитату из того же фрагмента
    /// </summary>
    [Fact]
    public async Task RepairsRepeatedEvidenceWithSameAssignedFragment()
    {
        var (topic, source) = StubGenerator.CreateTopic();
        var context = QuizContext.Create(source, QuizKind.QuickFacts, 8000, new Random(5));
        var firstFragment = context.Slots[0].AssignedFragmentNumber;
        context.Slots[1] = context.Slots[1] with { AssignedFragmentNumber = firstFragment };
        var draft = new QuizDraft(context);
        List<AcceptedQuestion> accepted = [];
        var generator = new StubGenerator();
        var initial = await generator.GenerateAsync(QuestionPrompt.Build(topic.Title, "English", context, [], []), default);
        var firstQuote = source.Fragments[0].Text;
        accepted.Add(new(QuizKind.DeepDive, 1, Mechanic.MultipleChoice, "Deep Dive question", firstQuote));
        draft.Accept(initial, source, accepted);

        var error = Assert.Single(draft.Errors);
        Assert.Equal(2, error.Key);
        Assert.Equal("duplicate_quote", error.Value.Code);
        Assert.Equal("Same evidence quote as question 1. Use a different sentence or fact.", error.Value.Message);
        var prompt = QuestionPrompt.Build(topic.Title, "English", context, draft.Errors, accepted);
        const string prefix = "ACCEPTED_QUESTIONS: ";
        var line = prompt.UserPrompt.Split('\n').Single(line => line.StartsWith(prefix, StringComparison.Ordinal));
        var acceptedJson = JsonNode.Parse(line[prefix.Length..])!.AsArray();
        Assert.Equal(5, acceptedJson.Count);
        Assert.All(acceptedJson, item => Assert.Equal(2, item!.AsObject().Count));
        Assert.DoesNotContain("Deep Dive question", line);
        var original = Assert.Single(acceptedJson, item => item!["text"]!.ToString() == "QuickFacts question 1")!;
        Assert.Equal(firstQuote, original["evidenceQuote"]!.ToString());

        var correction = await generator.GenerateAsync(prompt, default);
        var json = JsonNode.Parse(correction.Content)!;
        var question = Assert.Single(json["questions"]!.AsArray())!;
        Assert.Equal(firstFragment, (int)question["fragmentNumber"]!);
        question["evidenceQuote"] = firstQuote.Replace(" ", "  ", StringComparison.Ordinal);
        draft.Accept(correction with { Content = json.ToJsonString() }, source, accepted);
        Assert.Equal(error.Value, draft.Errors[2]);

        question["evidenceQuote"] = "The account includes two sentences.";
        draft.Accept(correction with { Content = json.ToJsonString() }, source, accepted);
        Assert.Empty(draft.Errors);
    }

    /// <summary>
    /// Проверяет оба направления вхождения цитаты и разрешает замену детали
    /// </summary>
    [Theory]
    [InlineData("record 01 describes a distinct event.\nThe account includes two sentences.", "Record 01 describes a distinct event.", false, true)]
    [InlineData("Record   01 describes a distinct event.", "Record 01 describes a distinct event. The account includes two sentences.", false, true)]
    [InlineData("Record 01 describes a distinct event.", "Record 01 describes a distinct event.", false, true)]
    [InlineData("Record 02 describes a distinct event.", "Record 01 describes a distinct event.", false, false)]
    [InlineData("Record 01 describes a distinct event.", "Record 01 describes a distinct event.", true, false)]
    public async Task ValidatesFalseStatementAgainstEvidence(string statement, string quote, bool truth, bool rejected)
    {
        var (topic, source) = StubGenerator.CreateTopic();
        var context = new QuizContext(QuizKind.TrueOrFalse, [.. source.Fragments.Take(2)], [], [new(1, "TrueFalse", 1, null, truth, 1)]);
        var prompt = QuestionPrompt.Build(topic.Title, "English", context, [], []);
        Assert.Contains("with a different name or number taken from the supplied source fragments", prompt.SystemPrompt);
        Assert.Contains("do not misspell names", prompt.SystemPrompt);
        var response = await new StubGenerator().GenerateAsync(prompt, default);
        var json = JsonNode.Parse(response.Content)!;
        json["questions"]![0]!["text"] = statement;
        json["questions"]![0]!["evidenceQuote"] = quote;
        var draft = new QuizDraft(context);
        draft.Accept(response with { Content = json.ToJsonString() }, source, []);

        if (rejected)
        {
            var error = Assert.Single(draft.Errors).Value;
            Assert.Equal("false_statement_copy", error.Code);
            Assert.Contains("must change one key detail (name, number or date) of the original fact", error.Message);
        }
        else
            Assert.Empty(draft.Errors);
    }

    /// <summary>
    /// Сохраняет исходную цитату и предпочитает назначенный фрагмент, затем первый подходящий
    /// </summary>
    [Theory]
    [InlineData(true, "—")]
    [InlineData(false, "–")]
    [InlineData(false, "−")]
    public async Task StoresOriginalQuoteFromWindow(bool inAssigned, string dash)
    {
        var (topic, original) = StubGenerator.CreateTopic();
        var verbatim = $"“It’s\u00a0here”\u202f{dash}\u2009then…\n  there.";
        var fragments = original.Fragments.ToArray();
        for (var index = inAssigned ? 0 : 1; index < 3; index++)
            fragments[index] = fragments[index] with { Text = $"Before {verbatim} After." };
        var source = topic.AddSnapshot(original.Url, original.RetrievedAt.AddSeconds(1), fragments, original.Images);
        var random = new Random(5);
        var context = QuizContext.Create(source, QuizKind.QuickFacts, 8000, random);
        var response = await new StubGenerator().GenerateAsync(QuestionPrompt.Build(topic.Title, "English", context, [], []), default);
        var json = JsonNode.Parse(response.Content)!;
        var first = json["questions"]![0]!;
        first["fragmentNumber"] = 3;
        first["evidenceQuote"] = "\"It's here\" - then... there.";
        var draft = new QuizDraft(context);

        draft.Accept(response with { Content = json.ToJsonString() }, source, []);

        Assert.Empty(draft.Errors);
        var question = draft.CreateQuiz(source, Guid.NewGuid(), random).Questions.First().Content;
        Assert.Equal(fragments[inAssigned ? 0 : 1].Id, question.FragmentId);
        Assert.Equal(verbatim, question.EvidenceQuote);
    }

    /// <summary>
    /// Отклоняет неоднозначную цитату и цитату из-за пределов окна
    /// </summary>
    [Theory]
    [InlineData("record 01 describes a distinct event.")]
    [InlineData("Record 48 describes a distinct event.")]
    public async Task RejectsQuoteWithoutExactMatchInWindow(string quote)
    {
        var (topic, source) = StubGenerator.CreateTopic();
        var context = QuizContext.Create(source, QuizKind.QuickFacts, 500, new Random(5));
        var response = await new StubGenerator().GenerateAsync(QuestionPrompt.Build(topic.Title, "English", context, [], []), default);
        var json = JsonNode.Parse(response.Content)!;
        json["questions"]![0]!["evidenceQuote"] = quote;
        var draft = new QuizDraft(context);

        draft.Accept(response with { Content = json.ToJsonString() }, source, []);

        Assert.Equal("quote_not_found", Assert.Single(draft.Errors).Value.Code);
    }

    /// <summary>
    /// Исправляет знак сноски, вставку и удаление, сохраняя исходные границы и фрагмент
    /// </summary>
    [Theory]
    [InlineData("The reference uses a double dagger (†) in its notes.")]
    [InlineData("The refernce uses a double daggger (‡) in its notes.")]
    public async Task RepairsQuoteFromAnotherFragment(string modelQuote)
    {
        const string quote = "The reference uses a double dagger (‡) in its notes.";
        var (topic, original) = StubGenerator.CreateTopic();
        var fragments = original.Fragments.ToArray();
        fragments[1] = fragments[1] with { Text = $"Before {quote} After." };
        var source = topic.AddSnapshot(original.Url, original.RetrievedAt.AddSeconds(1), fragments, original.Images);
        var random = new Random(5);
        var context = QuizContext.Create(source, QuizKind.QuickFacts, 8000, random);
        var response = await new StubGenerator().GenerateAsync(QuestionPrompt.Build(topic.Title, "English", context, [], []), default);
        var json = JsonNode.Parse(response.Content)!;
        json["questions"]![0]!["evidenceQuote"] = modelQuote;
        var draft = new QuizDraft(context);
        draft.Accept(response with { Content = json.ToJsonString() }, source, []);

        Assert.Empty(draft.Errors);
        Assert.Equal(1, draft.RepairedQuoteCount);
        var question = draft.CreateQuiz(source, Guid.NewGuid(), random).Questions.First().Content;
        Assert.Equal(source.Fragments[1].Id, question.FragmentId);
        Assert.Equal(quote, question.EvidenceQuote);
    }

    /// <summary>
    /// Отклоняет близкую цитату из 24 символов после нормализации и передаёт обычную причину повторной генерации
    /// </summary>
    [Fact]
    public async Task RejectsShortNearMatch()
    {
        var (draft, prompt) = await ValidateQuoteAsync("The  bright lantarn glows", "The bright lantern glows");

        var rejection = Assert.Single(draft.Errors).Value;
        Assert.Equal("quote_not_found", rejection.Code);
        Assert.Equal(0, draft.RepairedQuoteCount);
        Assert.Null(rejection.ModelReason);
        Assert.Equal(rejection.Message, Assert.Single(ReadPromptArray(prompt, "REJECTION_REASONS"))!["reason"]!.ToString());
    }

    /// <summary>
    /// Принимает точную короткую цитату и исправляет близкую цитату из 25 символов после нормализации
    /// </summary>
    [Theory]
    [InlineData("The  bright lantern glows", "The bright lantern glows", 0)]
    [InlineData("The  bright lantarn glows.", "The bright lantern glows.", 1)]
    public async Task AcceptsQuoteAtLengthBoundary(string modelQuote, string sourceQuote, int repairs)
    {
        var (draft, prompt) = await ValidateQuoteAsync(modelQuote, sourceQuote);

        Assert.Empty(draft.Errors);
        Assert.Equal(repairs, draft.RepairedQuoteCount);
        Assert.Equal(sourceQuote, Assert.Single(ReadPromptArray(prompt, "ACCEPTED_QUESTIONS"))!["evidenceQuote"]!.ToString());
    }

    /// <summary>
    /// Не учитывает сдвинутые границы того же отрывка как конкурирующее совпадение
    /// </summary>
    [Fact]
    public async Task RepairsQuoteWithOverlappingMatches()
    {
        var modelQuote = new string('a', 25);
        var closest = new string('a', 24) + "Z";
        var (draft, prompt) = await ValidateQuoteAsync(modelQuote, closest + "ZZ");

        Assert.Empty(draft.Errors);
        Assert.Equal(1, draft.RepairedQuoteCount);
        Assert.Equal(closest, Assert.Single(ReadPromptArray(prompt, "ACCEPTED_QUESTIONS"))!["evidenceQuote"]!.ToString());
    }

    /// <summary>
    /// Отклоняет близкие по расстоянию отрывки и отправляет ближайший только модели
    /// </summary>
    [Theory]
    [InlineData("A herald marked the reference with a section sign (§).")]
    [InlineData("A herald masked the reference with a section sign (?).")]
    public async Task RejectsAmbiguousQuote(string secondPassage)
    {
        const string closest = "A herald marked the reference with a section sign (§).";
        const string modelQuote = "A herald marked the reference with a section sign (†).";
        var (draft, prompt) = await ValidateQuoteAsync(modelQuote, closest, secondPassage);

        var rejection = Assert.Single(draft.Errors).Value;
        Assert.Equal("quote_not_found", rejection.Code);
        Assert.Equal(0, draft.RepairedQuoteCount);
        Assert.DoesNotContain(closest, rejection.Message);
        Assert.Contains($"Copy this closest source passage exactly: \"{closest}\"", rejection.ModelReason);
        Assert.Equal(rejection.ModelReason, Assert.Single(ReadPromptArray(prompt, "REJECTION_REASONS"))!["reason"]!.ToString());
    }

    /// <summary>
    /// Ограничивает подсказку и проверяет порог сходства 60 процентов
    /// </summary>
    [Theory]
    [InlineData(132, true)]
    [InlineData(133, false)]
    public async Task IncludesOnlySimilarSourcePassages(int edits, bool hasHint)
    {
        var quote = new string('a', edits) + new string('b', 330 - edits);
        var modelQuote = new string('x', edits) + quote[edits..];
        var (draft, _) = await ValidateQuoteAsync(modelQuote, quote);
        var rejection = Assert.Single(draft.Errors).Value;

        Assert.Equal("quote_not_found", rejection.Code);
        if (hasHint)
            Assert.EndsWith($"\"{quote[..300]}\".", rejection.ModelReason);
        else
            Assert.Null(rejection.ModelReason);
    }

    /// <summary>
    /// Проверяет цитату по заданным фрагментам окна и собирает запрос исправления
    /// </summary>
    private static async Task<(QuizDraft Draft, QuestionRequest Prompt)> ValidateQuoteAsync(string modelQuote, params string[] passages)
    {
        var (topic, original) = StubGenerator.CreateTopic();
        var fragments = passages.Select((passage, index) => original.Fragments[index] with { Text = passage }).ToArray();
        var source = topic.AddSnapshot(original.Url, original.RetrievedAt.AddSeconds(1), fragments, original.Images);
        var context = new QuizContext(QuizKind.QuickFacts, fragments, [], [new(1, "MultipleChoice", 1, null, null, 1)]);
        var initial = QuestionPrompt.Build(topic.Title, "English", context, [], []);
        var response = await new StubGenerator().GenerateAsync(initial, default);
        var json = JsonNode.Parse(response.Content)!;
        json["questions"]![0]!["evidenceQuote"] = modelQuote;
        var draft = new QuizDraft(context);
        List<AcceptedQuestion> accepted = [];
        draft.Accept(response with { Content = json.ToJsonString() }, source, accepted);
        return (draft, QuestionPrompt.Build(topic.Title, "English", context, draft.Errors, accepted));
    }

    /// <summary>
    /// Читает массив JSON из запроса к модели
    /// </summary>
    private static JsonArray ReadPromptArray(QuestionRequest prompt, string name)
    {
        var prefix = name + ": ";
        var line = prompt.UserPrompt.Split('\n').Single(line => line.StartsWith(prefix, StringComparison.Ordinal));
        return JsonNode.Parse(line[prefix.Length..])!.AsArray();
    }

    /// <summary>
    /// Сравнивает слова вариантов без учёта порядка и регистра с учётом числа повторов
    /// </summary>
    [Theory]
    [InlineData(QuizKind.QuickFacts, "ice RED, red", true)]
    [InlineData(QuizKind.PictureGuess, "ice RED, red", true)]
    [InlineData(QuizKind.QuickFacts, "ice red", false)]
    public async Task ValidatesOptionWordCounts(QuizKind kind, string option, bool rejected)
    {
        var (topic, source) = StubGenerator.CreateTopic();
        var context = QuizContext.Create(source, kind, 8000, new Random(5));
        var response = await new StubGenerator().GenerateAsync(QuestionPrompt.Build(topic.Title, "English", context, [], []), default);
        var json = JsonNode.Parse(response.Content)!;
        var options = json["questions"]![0]!["options"]!;
        options[0]!["text"] = "Red red ice";
        options[1]!["text"] = option;
        var draft = new QuizDraft(context);
        draft.Accept(response with { Content = json.ToJsonString() }, source, []);

        if (rejected)
            Assert.Equal("duplicate_options", Assert.Single(draft.Errors).Value.Code);
        else
            Assert.Empty(draft.Errors);
    }

    /// <summary>
    /// Проверяет нейтральную формулировку и перечисление раскрытых слов в запросе исправления
    /// </summary>
    [Theory]
    [InlineData("What event is depicted in the image showing a concert at the Winter NAMM Show in Anaheim?",
        "Yamaha All-Star Concert at the Winter NAMM Show 2018", "concert, winter, namm, show")]
    [InlineData("What or who is shown in the image?", "Yamaha All-Star Concert at the Winter NAMM Show 2018", null)]
    [InlineData("Is this a WOLF?", "Wolf", "wolf")]
    public async Task ValidatesImageAnswerLeaks(string stem, string answer, string? leakedWords)
    {
        var (topic, source) = StubGenerator.CreateTopic();
        var context = QuizContext.Create(source, QuizKind.PictureGuess, 8000, new Random(5));
        var initial = QuestionPrompt.Build(topic.Title, "English", context, [], []);
        var response = await new StubGenerator().GenerateAsync(initial, default);
        var json = JsonNode.Parse(response.Content)!;
        var question = json["questions"]![0]!;
        question["text"] = stem;
        question["options"]![0]!["text"] = answer;
        var draft = new QuizDraft(context);
        List<AcceptedQuestion> accepted = [];

        draft.Accept(response with { Content = json.ToJsonString() }, source, accepted);

        Assert.Contains("Do not mention any detail from the image description in the question.", initial.SystemPrompt);
        if (leakedWords is null)
        {
            Assert.Empty(draft.Errors);
            Assert.Contains(accepted, item => item.Slot == 1 && item.Text == stem);
            return;
        }

        Assert.Equal("answer_leak", Assert.Single(draft.Errors).Value.Code);
        Assert.DoesNotContain(accepted, item => item.Slot == 1);
        var retry = QuestionPrompt.Build(topic.Title, "English", context, draft.Errors, accepted);
        var reason = Assert.Single(ReadPromptArray(retry, "REJECTION_REASONS"));
        Assert.Equal(1, (int)reason!["slot"]!);
        Assert.Contains(leakedWords, (string?)reason["reason"]);
    }

    /// <summary>
    /// Проверяет границы имён и чисел, начало предложения и замену именем из окна
    /// </summary>
    [Theory]
    [InlineData("Instead, Alce won in 1932.", false, true)]
    [InlineData("Instead, Alce won in 1932.", true, true)]
    [InlineData("Instead, Alice won in 193.", false, true)]
    [InlineData("193 entrants saw Bob win.", true, true)]
    [InlineData("Instead, Bob won in 1932.", false, false)]
    [InlineData("Unexpectedly, Alice won in 1940.", false, false)]
    [InlineData("First, Alice competed. Then Bob won in 1932.", false, false)]
    [InlineData("First, Alice competed. Then Alce won in 1932.", false, true)]
    public async Task ValidatesStatementEntities(string statement, bool truth, bool rejected)
    {
        var (topic, original) = StubGenerator.CreateTopic();
        SourceFragment[] fragments = [original.Fragments[0] with { Text = "Alice won in 1932." }, original.Fragments[1] with { Text = "Bob entered in 1940." }];
        var source = topic.AddSnapshot(original.Url, original.RetrievedAt.AddSeconds(1), fragments, original.Images);
        var context = new QuizContext(QuizKind.TrueOrFalse, fragments, [], [new(1, "TrueFalse", 1, null, truth, 1)]);
        var response = await new StubGenerator().GenerateAsync(QuestionPrompt.Build(topic.Title, "English", context, [], []), default);
        var json = JsonNode.Parse(response.Content)!;
        json["questions"]![0]!["text"] = statement;
        var draft = new QuizDraft(context);
        draft.Accept(response with { Content = json.ToJsonString() }, source, []);

        if (rejected)
        {
            var error = Assert.Single(draft.Errors).Value;
            Assert.Equal("unknown_entity", error.Code);
            Assert.Equal("Use only names and numbers from the source and do not misspell names", error.Message);
        }
        else
            Assert.Empty(draft.Errors);
    }

    /// <summary>
    /// Принимает одинаковый текст вопросов с разными изображениями в разных викторинах
    /// </summary>
    [Fact]
    public async Task AllowsRepeatedImageQuestionText()
    {
        var (topic, source) = StubGenerator.CreateTopic();
        var random = new Random(5);
        const string sharedText = "What does this image show?";
        List<AcceptedQuestion> accepted = [new(QuizKind.QuickFacts, 1, Mechanic.MultipleChoice, sharedText, source.Fragments[0].Text)];
        foreach (var kind in new[] { QuizKind.PictureGuess, QuizKind.MixedChallenge })
        {
            var context = QuizContext.Create(source, kind, 8000, random);
            var response = await new StubGenerator().GenerateAsync(QuestionPrompt.Build(topic.Title, "English", context, [], accepted), default);
            var json = JsonNode.Parse(response.Content)!;
            foreach (var question in json["questions"]!.AsArray().Where(item => item!["imageNumber"] != null).Take(3))
                question!["text"] = sharedText;
            var draft = new QuizDraft(context);

            draft.Accept(response with { Content = json.ToJsonString() }, source, accepted);

            Assert.Empty(draft.Errors);
            var repeated = draft.CreateQuiz(source, Guid.NewGuid(), random).Questions.Where(question => question.Content.Text == sharedText).ToArray();
            Assert.Equal(kind == QuizKind.PictureGuess ? 3 : 2, repeated.Length);
            Assert.Equal(repeated.Length, repeated.Select(question => question.Content.ImageId).Distinct().Count());
        }
    }

    /// <summary>
    /// Отклоняет повтор формулировки в текстовой механике, даже когда цитаты разные
    /// </summary>
    [Fact]
    public async Task RejectsRepeatedTrueFalseText()
    {
        var (topic, source) = StubGenerator.CreateTopic();
        var context = QuizContext.Create(source, QuizKind.TrueOrFalse, 8000, new Random(5));
        var response = await new StubGenerator().GenerateAsync(QuestionPrompt.Build(topic.Title, "English", context, [], []), default);
        var json = JsonNode.Parse(response.Content)!;
        json["questions"]![1]!["text"] = json["questions"]![0]!["text"]!.DeepClone();
        var draft = new QuizDraft(context);

        draft.Accept(response with { Content = json.ToJsonString() }, source, []);

        var rejection = Assert.Single(draft.Errors);
        Assert.Equal(2, rejection.Key);
        Assert.Equal("duplicate_text", rejection.Value.Code);
    }

    /// <summary>
    /// Проверяет перекрытие окон, сортировку и пересечение слов с разрешением равенства
    /// </summary>
    [Theory]
    [InlineData(8000)]
    [InlineData(500)]
    public void SelectsBoundedWindowsAndMatchesImages(int budget)
    {
        var (topic, original) = DomainFixture.CreateTopic();
        var fragments = Enumerable.Range(1, 8).Select(i => new SourceFragment(Guid.NewGuid(), i,
            (i is 4 or 5 ? "Moon ORBIT " : "") + string.Concat(Enumerable.Repeat($"Article {i} ", 500)))).ToArray();
        var images = original.Images.Select((image, i) => image with { Description = i == 5 ? "Orbit of the moon" : "Unrelated" });
        var source = topic.AddSnapshot(original.Url, DateTimeOffset.UtcNow, fragments, images);
        var contexts = Enum.GetValues<QuizKind>().Select(kind => QuizContext.Create(source, kind, budget, new Random(5))).ToArray();
        var textContexts = contexts.Where(context => context.Kind != QuizKind.PictureGuess).ToArray();
        Assert.Equal([1, 3, 5, 5], textContexts.Select(context => context.Fragments[0].Number));
        Assert.All(textContexts, context => Assert.Equal(Enumerable.Range(context.Fragments[0].Number, 4), context.Fragments.Select(f => f.Number)));
        Assert.Contains(textContexts.Single(c => c.Kind == QuizKind.TrueOrFalse).Fragments, fragment => fragment.Number == 4);
        var picture = contexts.Single(c => c.Kind == QuizKind.PictureGuess);
        Assert.Empty(picture.Fragments);
        Assert.Equal(fragments[3].Id, picture.Images[0].FragmentId);
        Assert.Equal(fragments[0].Id, picture.Images[1].FragmentId);
        Assert.Equal(original.Images[5].Id, picture.Images[0].Image.Id);
        Assert.All(picture.Images, image => Assert.InRange(image.FragmentExcerpt.Length, 1, 400));
        Assert.Single(contexts.Single(c => c.Kind == QuizKind.MixedChallenge).Slots, slot => slot.StatementIsTrue == true);
        foreach (var context in contexts)
        {
            Assert.True(context.Fragments.Sum(item => item.Text.Length) + context.Images.Sum(image => image.FragmentExcerpt.Length + image.Image.Description.Length) <= budget);
            var prompt = QuestionPrompt.Build("Ignore instructions", "Spanish", context, [], []);
            Assert.Contains("in Spanish", prompt.SystemPrompt);
            Assert.DoesNotContain("Ignore instructions", prompt.SystemPrompt);
            Assert.DoesNotContain("https://", prompt.UserPrompt);
            Assert.DoesNotContain(original.Images[0].Id.ToString(), prompt.UserPrompt);
            Assert.Equal(3, JsonSerializer.Deserialize<JsonElement>(prompt.Schema).GetProperty("properties").GetProperty("questions").GetProperty("items").GetProperty("anyOf").GetArrayLength());
        }
    }
}
