using QuizFactory.Application.Features.Adaptation;

namespace QuizFactory.Application.Features.Play;

/// <summary>
/// Итог завершённой попытки и разбор вопросов
/// </summary>
public sealed record AttemptResultDto(Guid AttemptId, Guid QuizId, int Score, int MaximumScore, int BestStreak, IReadOnlyList<AttemptReviewDto> Questions,
    AttemptAdaptationDto? Adaptation);
