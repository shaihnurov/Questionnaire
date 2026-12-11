using Microsoft.EntityFrameworkCore;
using QuizFactory.Application.Common.Interfaces.Repositories;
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
        await ActiveJobs().OrderBy(job => job.Id).ToListAsync(cancellationToken);

    /// <summary>
    /// Выбирает ожидающие и выполняемые задания
    /// </summary>
    private IQueryable<GenerationJob> ActiveJobs() => 
        db.Set<GenerationJob>().Where(job => job.State == GenerationState.Pending || job.State == GenerationState.Running);

    /// <summary>
    /// Добавляет задание в контекст
    /// </summary>
    public void Add(GenerationJob job) => db.Add(job);
}
