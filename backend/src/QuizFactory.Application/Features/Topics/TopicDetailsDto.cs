using QuizFactory.Application.Features.Generation;

namespace QuizFactory.Application.Features.Topics;

/// <summary>
/// Тема и сохранённые материалы для редактора
/// </summary>
public sealed record TopicDetailsDto(TopicSummaryDto Topic, TopicSnapshotDto? Snapshot, bool IsEligible, string? IneligibilityReason, GenerationJobDto? LatestGenerationJob = null);
