using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Application.Exceptions;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Общие правила постановки задания и повторного запуска
/// </summary>
public sealed class GenerationQueue(
    ITopicRepository topics, IGenerationJobRepository jobs, IQuizRepository quizzes,
    GenerationRequirements requirements, GenerationStatusDto status, GenerationQueueSignal signal)
{
    /// <summary>
    /// Проверяет условия и сохраняет задание с защитой от гонки запросов
    /// </summary>
    public async Task<QueuedJobDto> EnqueueAsync(GenerationJob job, bool retry, CancellationToken token)
    {
        var topic = await topics.GetAsync(job.TopicId, token) ?? throw new QueueException(404, "topic_not_found", "Topic not found.");
        var stage = job.Stage.ToString();

        if (await jobs.GetActiveAsync(job.TopicId, token) is { } active)
            throw Conflict(active);
        if (retry && job.State != GenerationState.Failed)
            throw new QueueException(409, "job_not_retryable", "Only failed jobs can be retried.", stage);

        var saved = retry ? await quizzes.GetByGenerationJobAsync(job.Id, token) : [];
        if (saved.Count < Enum.GetValues<QuizKind>().Length)
        {
            if (!status.IsConfigured)
                throw new QueueException(503, "llm_not_configured", status.Reason!, stage);
            if (requirements.GetIneligibilityReason(SelectSource(topic, saved)) is string reason)
                throw new QueueException(422, "topic_ineligible", reason, "FetchingSources");
        }

        if (retry)
            job.Retry(saved.Count);
        else
            jobs.Add(job);

        if (!await jobs.TryEnqueueAsync(token))
        {
            if (await jobs.GetActiveAsync(job.TopicId, token) is { } concurrent)
                throw Conflict(concurrent);
            throw new QueueException(409, "job_not_retryable", "Job state changed. Refresh the topic.", stage);
        }

        signal.Notify();
        return new QueuedJobDto(job.Id);
    }

    /// <summary>
    /// Выбирает ревизию сохранённых квизов или последний снимок темы
    /// </summary>
    internal static SourceSnapshot? SelectSource(Topic topic, IReadOnlyList<Quiz> saved) =>
        saved.Count > 0 ? topic.Snapshots.SingleOrDefault(snapshot => snapshot.Id == saved[0].SourceSnapshotId)
            : topic.Snapshots.OrderByDescending(item => item.RetrievedAt).ThenBy(item => item.Id).FirstOrDefault();

    /// <summary>
    /// Указывает клиенту выполняющееся задание
    /// </summary>
    private static QueueException Conflict(GenerationJob job) =>
        new(409, "generation_already_active", "Generation is already active.", job.Stage.ToString(), job.Id);
}
