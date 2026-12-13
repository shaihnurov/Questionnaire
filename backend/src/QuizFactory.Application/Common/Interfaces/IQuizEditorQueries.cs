using QuizFactory.Application.Features.Quizzes;

namespace QuizFactory.Application.Common.Interfaces;

/// <summary>
/// Запросы для представлений редактора викторин
/// </summary>
public interface IQuizEditorQueries
{
    /// <summary>
    /// Читает викторину для редактора с исходной ревизией статьи
    /// </summary>
    Task<QuizDetailsDto?> ReadEditorQuizAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Читает список викторин темы для редактора
    /// </summary>
    Task<IReadOnlyList<QuizSummaryDto>> ListEditorQuizzesAsync(Guid topicId, CancellationToken cancellationToken);
}
