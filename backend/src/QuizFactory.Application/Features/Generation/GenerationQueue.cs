using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Общие правила постановки задания и повторного запуска
/// </summary>
public sealed class GenerationQueue(ITopicRepository topics, IGenerationJobRepository jobs, GenerationRequirements requirements, GenerationStatusDto status)
{
    /// <summary>
    /// Проверяет условия и сохраняет задание с защитой от гонки запросов
    /// </summary>
    public async Task<QueuedJobDto> EnqueueAsync(GenerationJob job, bool retry, CancellationToken token)
    {
        var topic = await topics.GetAsync(job.TopicId, token) ?? throw new QueueException(404, "topic_not_found", "Topic not found.");
        var stage = job.Stage.ToString();
        if (!status.IsConfigured)
            throw new QueueException(503, "llm_not_configured", status.Reason!, stage);
        if (await jobs.GetActiveAsync(job.TopicId, token) is { } active)
            throw Conflict(active);
        if (retry && job.State != GenerationState.Failed)
            throw new QueueException(409, "job_not_retryable", "Only failed jobs can be retried.", stage);
        var source = topic.Snapshots.OrderByDescending(item => item.RetrievedAt).ThenBy(item => item.Id).FirstOrDefault();
        if (requirements.GetIneligibilityReason(source) is string reason)
            throw new QueueException(422, "topic_ineligible", reason, "FetchingSources");
        if (retry)
            job.Retry();
        else
            jobs.Add(job);
        if (!await jobs.TryEnqueueAsync(token))
        {
            if (await jobs.GetActiveAsync(job.TopicId, token) is { } concurrent)
                throw Conflict(concurrent);
            throw new QueueException(409, "job_not_retryable", "Job state changed. Refresh the topic.", stage);
        }
        return new QueuedJobDto(job.Id);
    }

    /// <summary>
    /// Указывает клиенту выполняющееся задание
    /// </summary>
    private static QueueException Conflict(GenerationJob job) =>
        new(409, "generation_already_active", "Generation is already active.", job.Stage.ToString(), job.Id);
}
