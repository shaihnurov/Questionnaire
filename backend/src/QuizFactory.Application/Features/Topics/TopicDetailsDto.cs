using QuizFactory.Application.Features.Generation;
using QuizFactory.Application.Features.Quizzes;

namespace QuizFactory.Application.Features.Topics;

/// <summary>
/// Тема и сохранённые материалы для редактора
/// </summary>
public sealed record TopicDetailsDto(TopicSummaryDto Topic, TopicSnapshotDto? Snapshot, bool IsEligible, string? IneligibilityReason,
    GenerationJobDto? LatestGenerationJob, IReadOnlyList<QuizSummaryDto> Quizzes);
