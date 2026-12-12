using System.Text.Json.Serialization;
using QuizFactory.Application.Features.Quizzes;

namespace QuizFactory.Api.Controllers;

/// <summary>
/// Поля вопроса, которые редактор вправе заменить
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record UpdateQuizQuestionRequest([property: JsonRequired] long Version, [property: JsonRequired] string Text,
    [property: JsonRequired] AnswerOptionDto[] Options);
