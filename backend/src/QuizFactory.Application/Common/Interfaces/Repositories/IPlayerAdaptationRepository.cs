using QuizFactory.Application.Features.Adaptation;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;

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
    /// Читает сложность без загрузки истории
    /// </summary>
    Task<int?> GetStartingDifficultyAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Читает состояние игрока и последние события
    /// </summary>
    Task<AdaptationDto?> GetSummaryAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Читает событие результата из журнала игрока
    /// </summary>
    Task<AttemptAdaptationDto?> GetAttemptAdaptationAsync(Guid id, Guid attemptId, CancellationToken cancellationToken);

    /// <summary>
    /// Атомарно сохраняет адаптацию и связанные изменения попытки
    /// </summary>
    Task<AdaptationWriteResult> TrySaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Добавляет состояние в текущую единицу работы
    /// </summary>
    void Add(PlayerAdaptation adaptation);
}
