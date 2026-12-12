using System.Text.Json;
using System.Text.Json.Nodes;
using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Features.Generation;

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
                var fragment = source["fragments"]![0]!;
                item["fragmentNumber"] = fragment["number"]!.DeepClone();
                item["evidenceQuote"] = fragment["text"]!.ToString();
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
                case "progressive":
                    if (questions.Count == 6)
                    {
                        first["evidenceQuote"] = "Altered";
                        questions[1]!["difficulty"] = 3;
                    }
                    else if (questions.Count == 2)
                        questions[1]!["evidenceQuote"] = "Still incorrect";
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
        if (Defect == "multiple" && kind == "DeepDive")
            first["difficulty"] = 3;
        if (Defect == "repeated" && kind == "DeepDive")
            first["text"] = "QuickFacts question 1";
        var content = new JsonObject { ["questions"] = questions }.ToJsonString();
        if (kind == "QuickFacts" && Defect == "json")
            content = "{";
        return Task.FromResult(new ModelResponse(content, finish, true));
    }
}
