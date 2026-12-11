using QuizFactory.Domain.Entities;

namespace QuizFactory.Application.Common.Interfaces.Repositories;

/// <summary>
/// Хранилище тем со снимками источников
/// </summary>
public interface ITopicRepository
{
    /// <summary>
    /// Загружает тему для изменения с её материалами
    /// </summary>
    Task<Topic?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Добавляет тему в текущую единицу работы
    /// </summary>
    void Add(Topic topic);
}
