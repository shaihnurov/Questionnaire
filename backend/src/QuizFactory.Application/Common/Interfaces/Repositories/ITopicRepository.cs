using QuizFactory.Application.Features.Topics;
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
    /// Читает конкретный снимок материалов темы
    /// </summary>
    Task<SourceSnapshot?> GetSnapshotAsync(Guid topicId, Guid snapshotId, CancellationToken cancellationToken);

    /// <summary>
    /// Добавляет тему в текущую единицу работы
    /// </summary>
    void Add(Topic topic);

    /// <summary>
    /// Возвращает текущий рейтинг и сохранённые демонстрационные темы
    /// </summary>
    Task<IReadOnlyList<TopicSummaryDto>> ListAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Атомарно публикует новый рейтинг
    /// </summary>
    Task PublishRankingAsync(TopicRanking ranking, CancellationToken cancellationToken);

    /// <summary>
    /// Добавляет первый снимок или возвращает сохранённый конкурентным запросом
    /// </summary>
    Task<SourceSnapshot> SaveFirstSnapshotAsync(Topic topic, TopicMaterials materials, CancellationToken cancellationToken);
}
