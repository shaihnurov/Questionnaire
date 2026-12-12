using Microsoft.EntityFrameworkCore;
using Npgsql;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Domain.Entities;
using QuizFactory.Persistence.Context;

namespace QuizFactory.Persistence.Repositories;

/// <summary>
/// Репозиторий попыток в PostgreSQL
/// </summary>
internal sealed class AttemptRepository(QuizFactoryDbContext db) : IAttemptRepository
{
    /// <summary>
    /// Загружает попытку со снимком и выданными вопросами
    /// </summary>
    public Task<Attempt?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<Attempt>().SingleOrDefaultAsync(attempt => attempt.Id == id, cancellationToken);

    /// <inheritdoc/>
    public Task<Attempt?> GetOwnedAsync(Guid id, Guid playerId, bool trackChanges, CancellationToken cancellationToken)
    {
        var attempts = trackChanges ? db.Set<Attempt>().AsTracking() : db.Set<Attempt>().AsNoTracking();
        return attempts.SingleOrDefaultAsync(attempt => attempt.Id == id && attempt.PlayerId == playerId, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken)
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
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "PK_ServedQuestions" or "IX_ServedQuestions_AttemptId_QuestionId"
        })
        {
            return false;
        }
    }

    /// <summary>
    /// Добавляет попытку в контекст
    /// </summary>
    public void Add(Attempt attempt) => db.Add(attempt);
}
