using QuizFactory.Domain;

namespace QuizFactory.Application;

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
    /// Добавляет тему в текущую единицу работы
    /// </summary>
    void Add(Topic topic);
}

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
    /// Добавляет викторину в текущую единицу работы
    /// </summary>
    void Add(Quiz quiz);
}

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

/// <summary>
/// Хранилище игровых попыток
/// </summary>
public interface IAttemptRepository
{
    /// <summary>
    /// Загружает попытку для изменения
    /// </summary>
    Task<Attempt?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Добавляет попытку в текущую единицу работы
    /// </summary>
    void Add(Attempt attempt);
}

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
    /// Добавляет состояние в текущую единицу работы
    /// </summary>
    void Add(PlayerAdaptation adaptation);
}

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

/// <summary>
/// Атомарно фиксирует изменения всех репозиториев текущей области
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Сохраняет добавленные и изменённые агрегаты
    /// </summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
