using Microsoft.EntityFrameworkCore;
using QuizFactory.Application;
using QuizFactory.Domain;

namespace QuizFactory.Persistence;

/// <summary>
/// Репозиторий тем в PostgreSQL
/// </summary>
internal sealed class TopicRepository(QuizFactoryDbContext db) : ITopicRepository
{
    /// <summary>
    /// Загружает тему со снимками
    /// </summary>
    public Task<Topic?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<Topic>().Include(topic => topic.Snapshots).SingleOrDefaultAsync(topic => topic.Id == id, cancellationToken);

    /// <summary>
    /// Добавляет тему в контекст
    /// </summary>
    public void Add(Topic topic) => db.Add(topic);
}

/// <summary>
/// Репозиторий викторин в PostgreSQL
/// </summary>
internal sealed class QuizRepository(QuizFactoryDbContext db) : IQuizRepository
{
    /// <summary>
    /// Загружает викторину с вопросами
    /// </summary>
    public Task<Quiz?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<Quiz>().SingleOrDefaultAsync(quiz => quiz.Id == id, cancellationToken);

    /// <summary>
    /// Загружает викторины темы
    /// </summary>
    public async Task<IReadOnlyList<Quiz>> GetByTopicAsync(Guid topicId, CancellationToken cancellationToken) =>
        await db.Set<Quiz>().Where(quiz => quiz.TopicId == topicId).OrderBy(quiz => quiz.Kind).ThenBy(quiz => quiz.Id).ToListAsync(cancellationToken);

    /// <summary>
    /// Добавляет викторину в контекст
    /// </summary>
    public void Add(Quiz quiz) => db.Add(quiz);
}

/// <summary>
/// Репозиторий заданий в PostgreSQL
/// </summary>
internal sealed class GenerationJobRepository(QuizFactoryDbContext db) : IGenerationJobRepository
{
    /// <summary>
    /// Загружает задание по идентификатору
    /// </summary>
    public Task<GenerationJob?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<GenerationJob>().SingleOrDefaultAsync(job => job.Id == id, cancellationToken);

    /// <summary>
    /// Загружает незавершённое задание темы
    /// </summary>
    public Task<GenerationJob?> GetUnfinishedAsync(Guid topicId, CancellationToken cancellationToken) =>
        db.Set<GenerationJob>().SingleOrDefaultAsync(job => job.TopicId == topicId && !job.IsCompleted, cancellationToken);

    /// <summary>
    /// Загружает все незавершённые задания
    /// </summary>
    public async Task<IReadOnlyList<GenerationJob>> ListUnfinishedAsync(CancellationToken cancellationToken) =>
        await db.Set<GenerationJob>().Where(job => !job.IsCompleted).OrderBy(job => job.Id).ToListAsync(cancellationToken);

    /// <summary>
    /// Добавляет задание в контекст
    /// </summary>
    public void Add(GenerationJob job) => db.Add(job);
}

/// <summary>
/// Репозиторий попыток в PostgreSQL
/// </summary>
internal sealed class AttemptRepository(QuizFactoryDbContext db) : IAttemptRepository
{
    /// <summary>
    /// Загружает попытку со снимком и выданными вопросами
    /// </summary>
    public Task<Attempt?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<Attempt>().SingleOrDefaultAsync(attempt => attempt.Id == id, cancellationToken);

    /// <summary>
    /// Добавляет попытку в контекст
    /// </summary>
    public void Add(Attempt attempt) => db.Add(attempt);
}

/// <summary>
/// Репозиторий адаптации игроков в PostgreSQL
/// </summary>
internal sealed class PlayerAdaptationRepository(QuizFactoryDbContext db) : IPlayerAdaptationRepository
{
    /// <summary>
    /// Загружает состояние и журнал игрока
    /// </summary>
    public Task<PlayerAdaptation?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<PlayerAdaptation>().SingleOrDefaultAsync(adaptation => adaptation.Id == id, cancellationToken);

    /// <summary>
    /// Добавляет состояние в контекст
    /// </summary>
    public void Add(PlayerAdaptation adaptation) => db.Add(adaptation);
}

/// <summary>
/// Репозиторий адаптации механик в PostgreSQL
/// </summary>
internal sealed class MechanicAdaptationRepository(QuizFactoryDbContext db) : IMechanicAdaptationRepository
{
    /// <summary>
    /// Загружает веса механик и журнал
    /// </summary>
    public Task<MechanicAdaptation?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<MechanicAdaptation>().SingleOrDefaultAsync(adaptation => adaptation.Id == id, cancellationToken);

    /// <summary>
    /// Добавляет веса в контекст
    /// </summary>
    public void Add(MechanicAdaptation adaptation) => db.Add(adaptation);
}
