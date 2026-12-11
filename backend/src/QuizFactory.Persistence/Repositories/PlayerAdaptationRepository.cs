using Microsoft.EntityFrameworkCore;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Domain.Entities;
using QuizFactory.Persistence.Context;

namespace QuizFactory.Persistence.Repositories;

/// <summary>
/// Репозиторий адаптации игроков в PostgreSQL
/// </summary>
internal sealed class PlayerAdaptationRepository(QuizFactoryDbContext db) : IPlayerAdaptationRepository
{
    /// <summary>
    /// Загружает состояние и журнал игрока
    /// </summary>
    public Task<PlayerAdaptation?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<PlayerAdaptation>().SingleOrDefaultAsync(adaptation => adaptation.Id == id, cancellationToken);

    /// <summary>
    /// Добавляет состояние в контекст
    /// </summary>
    public void Add(PlayerAdaptation adaptation) => db.Add(adaptation);
}
