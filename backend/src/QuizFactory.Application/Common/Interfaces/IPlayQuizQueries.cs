using QuizFactory.Application.Features.Play;
using QuizFactory.Domain.Enums;

namespace QuizFactory.Application.Common.Interfaces;

/// <summary>
/// Запросы каталога и сведений о викторинах для игровых попыток
/// </summary>
public interface IPlayQuizQueries
{
    /// <summary>
    /// Читает опубликованные викторины с размером включённого пула
    /// </summary>
    Task<IReadOnlyList<PlayQuizDto>> ListReadyAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Читает адрес закреплённой ревизии источника
    /// </summary>
    Task<Uri> GetOriginalSourceUrlAsync(Guid quizId, CancellationToken cancellationToken);

    /// <summary>
    /// Читает адрес источника и данные для журнала адаптации при завершении попытки
    /// </summary>
    Task<(Uri SourceUrl, QuizKind QuizKind, string TopicTitle)> GetCompletionDetailsAsync(Guid quizId, CancellationToken cancellationToken);
}
