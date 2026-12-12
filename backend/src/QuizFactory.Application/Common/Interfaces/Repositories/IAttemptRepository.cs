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
    /// Загружает попытку владельца, при необходимости отслеживая изменения
    /// </summary>
    Task<Attempt?> GetOwnedAsync(Guid id, Guid playerId, bool trackChanges, CancellationToken cancellationToken);

    /// <summary>
    /// Атомарно сохраняет попытку и возвращает false при конфликте записи
    /// </summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Добавляет попытку в текущую единицу работы
    /// </summary>
    void Add(Attempt attempt);
}
