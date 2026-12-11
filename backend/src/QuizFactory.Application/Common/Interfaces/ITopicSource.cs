using QuizFactory.Application.Features.Topics;
using QuizFactory.Domain.Entities;

namespace QuizFactory.Application.Common.Interfaces;

/// <summary>
/// Получает рейтинг и материалы из внешнего источника тем
/// </summary>
public interface ITopicSource
{
    /// <summary>
    /// Получает последний доступный рейтинг
    /// </summary>
    Task<TopicRanking> GetRankingAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Загружает материалы по идентификатору статьи
    /// </summary>
    Task<TopicMaterials> GetMaterialsAsync(long pageId, CancellationToken cancellationToken);
}
