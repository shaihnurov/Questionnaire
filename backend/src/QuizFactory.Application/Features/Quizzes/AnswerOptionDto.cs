using System.Text.Json.Serialization;

namespace QuizFactory.Application.Features.Quizzes;

/// <summary>
/// Текст варианта ответа и отметка правильности
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AnswerOptionDto([property: JsonRequired] string Text, [property: JsonRequired] bool IsCorrect);
