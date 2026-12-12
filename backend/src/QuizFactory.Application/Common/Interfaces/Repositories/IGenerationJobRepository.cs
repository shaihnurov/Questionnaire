using QuizFactory.Application.Features.Generation;
using QuizFactory.Domain.Entities;

namespace QuizFactory.Application.Common.Interfaces.Repositories;

/// <summary>
/// Хранилище заданий генерации
/// </summary>
public interface IGenerationJobRepository
{
    /// <summary>
    /// Загружает задание для изменения
    /// </summary>
    Task<GenerationJob?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Загружает активное задание темы
    /// </summary>
    Task<GenerationJob?> GetActiveAsync(Guid topicId, CancellationToken cancellationToken);

    /// <summary>
    /// Загружает активные задания для восстановления после запуска
    /// </summary>
    Task<IReadOnlyList<GenerationJob>> ListActiveAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Добавляет задание в текущую единицу работы
    /// </summary>
    void Add(GenerationJob job);

    /// <summary>
    /// Загружает состояние конкретного задания или последнее задание темы
    /// </summary>
    Task<GenerationJobDto?> ReadAsync(Guid? jobId, Guid? topicId, CancellationToken token);

    /// <summary>
    /// Фиксирует постановку и сообщает о конфликте параллельных запросов
    /// </summary>
    Task<bool> TryEnqueueAsync(CancellationToken token);
}
