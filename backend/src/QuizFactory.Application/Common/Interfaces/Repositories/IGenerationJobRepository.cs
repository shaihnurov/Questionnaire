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
    /// Загружает незавершённое задание темы, включая задание с ошибкой
    /// </summary>
    Task<GenerationJob?> GetUnfinishedAsync(Guid topicId, CancellationToken cancellationToken);

    /// <summary>
    /// Загружает незавершённые задания для восстановления после запуска
    /// </summary>
    Task<IReadOnlyList<GenerationJob>> ListUnfinishedAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Добавляет задание в текущую единицу работы
    /// </summary>
    void Add(GenerationJob job);
}
