using QuizFactory.Application.Features.Quizzes;
using System.Text.Json.Serialization;

namespace QuizFactory.Api.Request;

/// <summary>
/// Поля вопроса, которые редактор вправе заменить
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record UpdateQuizQuestionRequest([property: JsonRequired] long Version, [property: JsonRequired] string Text,
    [property: JsonRequired] AnswerOptionDto[] Options);
