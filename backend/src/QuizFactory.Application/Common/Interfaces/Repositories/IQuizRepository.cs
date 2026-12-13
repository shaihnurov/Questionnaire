using QuizFactory.Domain.Entities;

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
    /// Сохраняет правку и возвращает false при конфликте версий
    /// </summary>
    Task<bool> SaveEditorChangesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Добавляет викторину в текущую единицу работы
    /// </summary>
    void Add(Quiz quiz);
}
