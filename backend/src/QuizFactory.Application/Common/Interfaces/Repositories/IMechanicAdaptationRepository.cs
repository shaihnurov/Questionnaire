using QuizFactory.Domain.Entities;

namespace QuizFactory.Application.Common.Interfaces.Repositories;

/// <summary>
/// Хранилище общего состояния механик
/// </summary>
public interface IMechanicAdaptationRepository
{
    /// <summary>
    /// Загружает состояние механик вместе с журналом
    /// </summary>
    Task<MechanicAdaptation?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Добавляет состояние в текущую единицу работы
    /// </summary>
    void Add(MechanicAdaptation adaptation);
}
