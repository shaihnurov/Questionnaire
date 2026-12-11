using Microsoft.EntityFrameworkCore;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Domain.Entities;
using QuizFactory.Persistence.Context;

namespace QuizFactory.Persistence.Repositories;

/// <summary>
/// Репозиторий тем в PostgreSQL
/// </summary>
internal sealed class TopicRepository(QuizFactoryDbContext db) : ITopicRepository
{
    /// <summary>
    /// Загружает тему со снимками
    /// </summary>
    public Task<Topic?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<Topic>().Include(topic => topic.Snapshots).SingleOrDefaultAsync(topic => topic.Id == id, cancellationToken);

    /// <summary>
    /// Добавляет тему в контекст
    /// </summary>
    public void Add(Topic topic) => db.Add(topic);
}
