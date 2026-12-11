using Microsoft.EntityFrameworkCore;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Domain.Entities;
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
    /// Загружает незавершённое задание темы
    /// </summary>
    public Task<GenerationJob?> GetUnfinishedAsync(Guid topicId, CancellationToken cancellationToken) =>
        db.Set<GenerationJob>().SingleOrDefaultAsync(job => job.TopicId == topicId && !job.IsCompleted, cancellationToken);

    /// <summary>
    /// Загружает все незавершённые задания
    /// </summary>
    public async Task<IReadOnlyList<GenerationJob>> ListUnfinishedAsync(CancellationToken cancellationToken) =>
        await db.Set<GenerationJob>().Where(job => !job.IsCompleted).OrderBy(job => job.Id).ToListAsync(cancellationToken);

    /// <summary>
    /// Добавляет задание в контекст
    /// </summary>
    public void Add(GenerationJob job) => db.Add(job);
}
