using QuizFactory.Domain.Entities;

namespace QuizFactory.Application.Common.Interfaces.Repositories;

/// <summary>
/// Хранилище викторин с пулами вопросов
/// </summary>
public interface IQuizRepository
{
    /// <summary>
    /// Загружает викторину для изменения
    /// </summary>
    Task<Quiz?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Загружает викторины темы для изменения
    /// </summary>
    Task<IReadOnlyList<Quiz>> GetByTopicAsync(Guid topicId, CancellationToken cancellationToken);

    /// <summary>
    /// Добавляет викторину в текущую единицу работы
    /// </summary>
    void Add(Quiz quiz);
}
