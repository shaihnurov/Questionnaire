using QuizFactory.Application.Features.Play;
using QuizFactory.Application.Features.Quizzes;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;

namespace QuizFactory.Application.Common.Interfaces.Repositories;

/// <summary>
/// Хранилище викторин с пулами вопросов
/// </summary>
public interface IQuizRepository
{
    /// <summary>
    /// Загружает викторину для изменения
    /// </summary>
    Task<Quiz?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Загружает викторины темы для изменения
    /// </summary>
    Task<IReadOnlyList<Quiz>> GetByTopicAsync(Guid topicId, CancellationToken cancellationToken);

    /// <summary>
    /// Читает сохранённые квизы задания вместе с вопросами
    /// </summary>
    Task<IReadOnlyList<Quiz>> GetByGenerationJobAsync(Guid jobId, CancellationToken cancellationToken);

    /// <summary>
    /// Сохраняет квиз с вопросами в отдельной транзакции
    /// </summary>
    Task<bool> TrySaveGeneratedAsync(Quiz quiz, CancellationToken cancellationToken);

    /// <summary>
    /// Читает викторину для редактора с исходной ревизией статьи
    /// </summary>
    Task<QuizDetailsDto?> ReadEditorQuizAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Читает список викторин темы для редактора
    /// </summary>
    Task<IReadOnlyList<QuizSummaryDto>> ListEditorQuizzesAsync(Guid topicId, CancellationToken cancellationToken);

    /// <summary>
    /// Читает опубликованные викторины с размером включённого пула
    /// </summary>
    Task<IReadOnlyList<PlayQuizDto>> ListReadyAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Читает адрес закреплённой ревизии источника
    /// </summary>
    Task<Uri> GetOriginalSourceUrlAsync(Guid quizId, CancellationToken cancellationToken);

    /// <summary>
    /// Читает тип викторины и название темы для журнала адаптации
    /// </summary>
    Task<(QuizKind QuizKind, string TopicTitle)> GetAdaptationDetailsAsync(Guid quizId, CancellationToken cancellationToken);

    /// <summary>
    /// Читает исходный снимок викторины для проверки правки
    /// </summary>
    Task<SourceSnapshot?> GetSourceSnapshotAsync(Guid topicId, Guid snapshotId, CancellationToken cancellationToken);

    /// <summary>
    /// Сохраняет правку и возвращает false при конфликте версий
    /// </summary>
    Task<bool> SaveEditorChangesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Добавляет викторину в текущую единицу работы
    /// </summary>
    void Add(Quiz quiz);
}
