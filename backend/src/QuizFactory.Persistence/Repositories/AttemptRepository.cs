using Microsoft.EntityFrameworkCore;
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

    /// <summary>
    /// Добавляет попытку в контекст
    /// </summary>
    public void Add(Attempt attempt) => db.Add(attempt);
}
