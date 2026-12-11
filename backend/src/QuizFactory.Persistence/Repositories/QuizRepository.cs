using Microsoft.EntityFrameworkCore;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Domain.Entities;
using QuizFactory.Persistence.Context;

namespace QuizFactory.Persistence.Repositories;

/// <summary>
/// Репозиторий викторин в PostgreSQL
/// </summary>
internal sealed class QuizRepository(QuizFactoryDbContext db) : IQuizRepository
{
    /// <summary>
    /// Загружает викторину с вопросами
    /// </summary>
    public Task<Quiz?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<Quiz>().SingleOrDefaultAsync(quiz => quiz.Id == id, cancellationToken);

    /// <summary>
    /// Загружает викторины темы
    /// </summary>
    public async Task<IReadOnlyList<Quiz>> GetByTopicAsync(Guid topicId, CancellationToken cancellationToken) =>
        await db.Set<Quiz>().Where(quiz => quiz.TopicId == topicId).OrderBy(quiz => quiz.Kind).ThenBy(quiz => quiz.Id).ToListAsync(cancellationToken);

    /// <summary>
    /// Добавляет викторину в контекст
    /// </summary>
    public void Add(Quiz quiz) => db.Add(quiz);
}
