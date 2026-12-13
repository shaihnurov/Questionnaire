using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Features.Generation;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.ValueObjects;
using QuizFactory.Tests.Domain;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace QuizFactory.IntegrationTests.Generation;

/// <summary>
/// Детерминированная подмена клиента модели для тестов
/// </summary>
internal sealed class StubGenerator : IQuestionGenerator
{
    /// <summary>
    /// Имитирует дефект основного или повторного ответа
    /// </summary>
    public string? Defect { get; set; }

    /// <summary>
    /// Запросы для проверки повторов
    /// </summary>
    public List<QuestionRequest> Requests { get; } = [];

    /// <summary>
    /// Готовит разные цитаты для всех окон статьи и изображений
    /// </summary>
    public static (Topic Topic, SourceSnapshot Source) CreateTopic()
    {
        var (topic, original) = DomainFixture.CreateTopic();
        var fragments = Enumerable.Range(1, 48).Select(i => new SourceFragment(Guid.NewGuid(), i,
            $"Record {i:D2} describes a distinct event. The account includes two sentences."));
        var images = original.Images.Select((image, index) => image with { Description = $"Image description {index + 1}" });
        return (topic, topic.AddSnapshot(original.Url, original.RetrievedAt.AddSeconds(1), fragments, images));
    }

    /// <inheritdoc/>
    public Task<ModelResponse> GenerateAsync(QuestionRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        var lines = request.UserPrompt.Split('\n').Select(line => line.Trim()).ToArray();
        var kind = lines[0].Split(' ')[1];
        var slots = JsonNode.Parse(lines[2]["SLOTS: ".Length..])!.AsArray();
        var source = JsonNode.Parse(lines.Single(line => line.StartsWith('{')))!;
        var questions = new JsonArray();
        foreach (var slot in slots)
        {
            var item = slot!.DeepClone().AsObject();
            item.Remove("statementIsTrue");
            item["text"] = $"{kind} question {item["slot"]}";
            if (!item.ContainsKey("imageNumber"))
            {
                var assigned = (int)item["assignedFragmentNumber"]!;
                item.Remove("assignedFragmentNumber");
                var fragment = source["fragments"]!.AsArray().Single(entry => (int)entry!["number"]! == assigned)!;
                item["fragmentNumber"] = fragment["number"]!.DeepClone();
                item["evidenceQuote"] = fragment["text"]!.ToString();
                if (item["mechanic"]!.ToString() == "TrueFalse")
                    item["text"] = $"Statement {assigned:D2} concerns {kind.ToLowerInvariant()}.";
            }
            if (item["mechanic"]!.ToString() != "TrueFalse")
                item["options"] = JsonSerializer.SerializeToNode(new[] { "Alpha", "Beta", "Gamma", "Delta" }.Select(text => new { text, isCorrect = text == "Alpha" }));
            questions.Add(item);
        }
        var first = questions[0]!.AsObject();
        var finish = "stop";
        if (kind == "QuickFacts")
        {
            switch (Defect)
            {
                case "length": finish = "length"; break;
                case "missing": first.Remove("evidenceQuote"); break;
                case "multiple":
                case "quote": first["evidenceQuote"] = "Altered"; break;
                case "repair": first["evidenceQuote"] = "Record 01 describes a distinct † event."; break;
                case "progressive":
                    if (questions.Count == 6)
                    {
                        first["evidenceQuote"] = "Altered";
                        questions[1]!["difficulty"] = 3;
                    }
                    else if (request.RegenerationRound == 1 && (int)first["slot"]! == 2)
                        first["text"] = "QuickFacts question 1";
                    break;
                case "duplicate": first["options"]![1]!["text"] = " alpha "; break;
                case "mechanic": first["mechanic"] = "ImageReveal"; break;
                case "leak":
                    first["options"]![0]!["text"] = "Planet";
                    first["text"] = "Is it a PLANET?";
                    break;
                case "correct": first["options"]![1]!["isCorrect"] = true; break;
                case "field": first["extra"] = true; break;
                case "slot": first["slot"] = 99; break;
                case "difficulty": first["difficulty"] = 3; break;
            }
        }
        if (Defect == "image" && kind == "PictureGuess")
            first["imageNumber"] = 99;
        if (Defect is "multiple" or "deep_dive" && kind == "DeepDive")
            first["difficulty"] = 3;
        if (Defect == "repeated" && kind == "DeepDive")
            first["text"] = "QuickFacts question 1";
        var content = new JsonObject { ["questions"] = questions }.ToJsonString();
        if (kind == "QuickFacts" && Defect == "json")
            content = "{";
        return Task.FromResult(new ModelResponse(content, finish, true));
    }
}
