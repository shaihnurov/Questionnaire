using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Domain.Entities;
using QuizFactory.Persistence.Context;

namespace QuizFactory.Persistence.Repositories;

/// <summary>
/// Репозиторий викторин в PostgreSQL
/// </summary>
internal sealed class QuizRepository(QuizFactoryDbContext db, DbContextOptions<QuizFactoryDbContext> options, ILogger<QuizRepository> logger) : IQuizRepository
{
    /// <inheritdoc/>
    public Task<Quiz?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<Quiz>().SingleOrDefaultAsync(quiz => quiz.Id == id, cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Quiz>> GetByTopicAsync(Guid topicId, CancellationToken cancellationToken) =>
        await db.Set<Quiz>().Where(quiz => quiz.TopicId == topicId).OrderBy(quiz => quiz.Kind).ThenBy(quiz => quiz.Id).ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Quiz>> GetByGenerationJobAsync(Guid jobId, CancellationToken cancellationToken) =>
        await db.Set<Quiz>().AsNoTracking().Where(quiz => quiz.GenerationJobId == jobId).OrderBy(quiz => quiz.Kind).ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<bool> TrySaveGeneratedAsync(Quiz quiz, CancellationToken cancellationToken)
    {
        await using var saveContext = new QuizFactoryDbContext(options);
        saveContext.Add(quiz);
        try
        {
            await saveContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            logger.LogWarning("Could not save quiz {QuizKind} for generation job {JobId}", quiz.Kind, quiz.GenerationJobId);
            return false;
        }
    }

    /// <inheritdoc/>
    public async Task<bool> SaveEditorChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public void Add(Quiz quiz) => db.Add(quiz);
}
