using QuizFactory.Domain.Services;

namespace QuizFactory.Application.Features.Adaptation;

/// <summary>
/// Действующие правила выбора стартовой сложности
/// </summary>
public sealed record AdaptationRulesDto(int Initial, int Min, int Max, int UpPercent, int DownPercent)
{
    /// <summary>
    /// Правила из доменной модели
    /// </summary>
    public static AdaptationRulesDto Current { get; } =
        new(DifficultyRules.Initial, DifficultyRules.Min, DifficultyRules.Max, DifficultyRules.UpPercent, DifficultyRules.DownPercent);
}
