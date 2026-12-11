using QuizFactory.Domain.Entities;

namespace QuizFactory.Application.Common.Interfaces.Repositories;

/// <summary>
/// Хранилище состояний адаптации игроков
/// </summary>
public interface IPlayerAdaptationRepository
{
    /// <summary>
    /// Загружает состояние игрока вместе с журналом
    /// </summary>
    Task<PlayerAdaptation?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Добавляет состояние в текущую единицу работы
    /// </summary>
    void Add(PlayerAdaptation adaptation);
}
