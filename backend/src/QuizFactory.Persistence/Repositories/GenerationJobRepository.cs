using Microsoft.EntityFrameworkCore;
using Npgsql;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Application.Features.Generation;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Persistence.Context;

namespace QuizFactory.Persistence.Repositories;

/// <summary>
/// Репозиторий заданий в PostgreSQL
/// </summary>
internal sealed class GenerationJobRepository(QuizFactoryDbContext db) : IGenerationJobRepository
{
    /// <summary>
    /// Загружает задание по идентификатору
    /// </summary>
    public Task<GenerationJob?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<GenerationJob>().SingleOrDefaultAsync(job => job.Id == id, cancellationToken);

    /// <summary>
    /// Загружает активное задание темы
    /// </summary>
    public Task<GenerationJob?> GetActiveAsync(Guid topicId, CancellationToken cancellationToken) =>
        ActiveJobs().SingleOrDefaultAsync(job => job.TopicId == topicId, cancellationToken);

    /// <summary>
    /// Загружает все активные задания
    /// </summary>
    public async Task<IReadOnlyList<GenerationJob>> ListActiveAsync(CancellationToken cancellationToken) =>
        await ActiveJobs().OrderBy(job => job.QueuedAt).ThenBy(job => job.Id).ToListAsync(cancellationToken);

    /// <summary>
    /// Выбирает ожидающие и выполняемые задания
    /// </summary>
    private IQueryable<GenerationJob> ActiveJobs() =>
        db.Set<GenerationJob>().Where(job => job.State == GenerationState.Pending || job.State == GenerationState.Running);

    /// <summary>
    /// Добавляет задание в контекст
    /// </summary>
    public void Add(GenerationJob job) => db.Add(job);

    /// <inheritdoc/>
    public async Task<GenerationJobDto?> ReadAsync(Guid? jobId, Guid? topicId, CancellationToken token)
    {
        var query = db.Set<GenerationJob>().AsNoTracking();
        query = jobId.HasValue ? query.Where(job => job.Id == jobId) : query.Where(job => job.TopicId == topicId);
        var item = await query.OrderByDescending(job => job.State == GenerationState.Pending || job.State == GenerationState.Running)
            .ThenByDescending(job => job.QueuedAt).ThenBy(job => job.Id)
            .Select(job => new
            {
                job.Id,
                job.TopicId,
                job.State,
                job.Stage,
                job.CompletedQuizzes,
                job.Error,
                job.FailedQuizzes,
                Links = db.Set<Quiz>().Where(quiz => quiz.GenerationJobId == job.Id).OrderBy(quiz => quiz.Kind).Select(quiz => new { quiz.Id, quiz.Kind }).ToArray()
            }).FirstOrDefaultAsync(token);
        if (item is null)
            return null;
        var progress = item.State == GenerationState.Pending ? item.Links.Length : item.CompletedQuizzes;
        return new GenerationJobDto(item.Id, item.TopicId, item.State.ToString(), item.Stage.ToString(), progress, Enum.GetValues<QuizKind>().Length,
            item.Error, item.Links.Select(link => new QuizLinkDto(link.Id, link.Kind.ToString())).ToArray(),
            item.FailedQuizzes.Select(failure => new FailedQuizDto(failure.Kind.ToString(), failure.Reasons.ToArray())).ToArray());
    }

    /// <inheritdoc/>
    public async Task<bool> TryEnqueueAsync(CancellationToken token)
    {
        try
        {
            await db.SaveChangesAsync(token);
            return true;
        }
        catch (DbUpdateException error) when (error is DbUpdateConcurrencyException || error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
