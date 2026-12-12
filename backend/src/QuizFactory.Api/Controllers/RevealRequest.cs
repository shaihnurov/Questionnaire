using System.Text.Json.Serialization;

namespace QuizFactory.Api.Controllers;

/// <summary>
/// Вопрос и уровень изображения на момент раскрытия
/// </summary>
public sealed record RevealRequest([property: JsonRequired] Guid QuestionId, [property: JsonRequired] int ExpectedRevealCount);
