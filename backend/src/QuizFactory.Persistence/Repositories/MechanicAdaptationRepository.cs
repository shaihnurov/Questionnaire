using Microsoft.EntityFrameworkCore;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Domain.Entities;
using QuizFactory.Persistence.Context;

namespace QuizFactory.Persistence.Repositories;

/// <summary>
/// Репозиторий адаптации механик в PostgreSQL
/// </summary>
internal sealed class MechanicAdaptationRepository(QuizFactoryDbContext db) : IMechanicAdaptationRepository
{
    /// <summary>
    /// Загружает веса механик и журнал
    /// </summary>
    public Task<MechanicAdaptation?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<MechanicAdaptation>().SingleOrDefaultAsync(adaptation => adaptation.Id == id, cancellationToken);

    /// <summary>
    /// Добавляет веса в контекст
    /// </summary>
    public void Add(MechanicAdaptation adaptation) => db.Add(adaptation);
}
