using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace QuizFactory.Api.Controllers;

/// <summary>
/// Отказ в публикации с текущим и требуемым числом включённых вопросов
/// </summary>
public sealed class QuizReadinessProblemDetails : ProblemDetails
{
    /// <summary>
    /// Стабильный код отказа
    /// </summary>
    [Required]
    public string Code { get; init; } = "insufficient_enabled_questions";

    /// <summary>
    /// Минимум включённых вопросов для публикации
    /// </summary>
    [Required]
    public required int RequiredEnabledQuestions { get; init; }

    /// <summary>
    /// Текущее число включённых вопросов
    /// </summary>
    [Required]
    public required int EnabledQuestions { get; init; }
}
