using System.Text.Json;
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
    [InlineData("missing")]
    [InlineData("quote")]
    [InlineData("duplicate")]
    [InlineData("mechanic")]
    [InlineData("correct")]
    [InlineData("leak")]
    [InlineData("field")]
    [InlineData("slot")]
    [InlineData("difficulty")]
    [InlineData("json")]
    [InlineData("image")]
    [InlineData("repeated")]
    public async Task RepairsOnlyRejectedSlots(string defect)
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var kind = defect switch { "image" => QuizKind.PictureGuess, "repeated" => QuizKind.DeepDive, _ => QuizKind.QuickFacts };
        var random = new Random(12);
        var context = QuizContext.Create(source, kind, 8000, random);
        var generator = new StubGenerator { Defect = defect };
        var draft = new QuizDraft(context);
        Dictionary<string, (QuizKind Kind, int Slot)> accepted = [];
        if (defect == "repeated")
            accepted.Add("QuickFacts question 1", (QuizKind.QuickFacts, 1));
        async Task GenerateAsync()
        {
            var prompt = QuestionPrompt.Build(topic.Title, "English", context, draft.Errors, accepted.Keys);
            draft.Accept(await generator.GenerateAsync(prompt, default), source, accepted);
        }
        await GenerateAsync();
        Assert.Equal(defect is "json" or "slot" ? 6 : 1, draft.Errors.Count);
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
        var (topic, source) = DomainFixture.CreateTopic();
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
    /// Проверяет отдельные окна, сортировку и пересечение слов с разрешением равенства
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
        var numbers = contexts.SelectMany(context => context.Fragments.Select(f => f.Number)).ToArray();
        Assert.Equal(numbers.Length, numbers.Distinct().Count());
        Assert.Equal(1, contexts.Single(c => c.Kind == QuizKind.QuickFacts).Fragments.First().Number);
        Assert.Equal(8, contexts.Single(c => c.Kind == QuizKind.DeepDive).Fragments.Last().Number);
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
