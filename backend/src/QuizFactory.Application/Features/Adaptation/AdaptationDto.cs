using QuizFactory.Domain.Services;

namespace QuizFactory.Application.Features.Adaptation;

/// <summary>
/// Стартовая сложность игрока, правила и свежие события
/// </summary>
public sealed record AdaptationDto(int StartingDifficulty, AdaptationRulesDto Rules, IReadOnlyList<AdaptationEventDto> Events)
{
    /// <summary>
    /// Состояние нового игрока и результат сброса
    /// </summary>
    internal static AdaptationDto Initial { get; } = new(DifficultyRules.Initial, AdaptationRulesDto.Current, []);
}
