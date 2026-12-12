using System.Text.Json.Serialization;

namespace QuizFactory.Api.Controllers;

/// <summary>
/// Выбранный ответ на выданный вопрос
/// </summary>
public sealed record AnswerRequest([property: JsonRequired] Guid QuestionId, [property: JsonRequired] int OptionIndex);
