using QuizFactory.Domain.Entities;

namespace QuizFactory.Application.Common.Interfaces.Repositories;

/// <summary>
/// Хранилище игровых попыток
/// </summary>
public interface IAttemptRepository
{
    /// <summary>
    /// Загружает попытку для изменения
    /// </summary>
    Task<Attempt?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Добавляет попытку в текущую единицу работы
    /// </summary>
    void Add(Attempt attempt);
}
