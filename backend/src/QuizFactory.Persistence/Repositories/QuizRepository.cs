using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Application.Features.Play;
using QuizFactory.Application.Features.Quizzes;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Persistence.Context;

namespace QuizFactory.Persistence.Repositories;

/// <summary>
/// Репозиторий викторин в PostgreSQL
/// </summary>
internal sealed class QuizRepository(QuizFactoryDbContext db, DbContextOptions<QuizFactoryDbContext> options, ILogger<QuizRepository> logger) : IQuizRepository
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

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Quiz>> GetByGenerationJobAsync(Guid jobId, CancellationToken cancellationToken) =>
        await db.Set<Quiz>().AsNoTracking().Where(quiz => quiz.GenerationJobId == jobId).OrderBy(quiz => quiz.Kind).ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<bool> TrySaveGeneratedAsync(Quiz quiz, CancellationToken cancellationToken)
    {
        await using var saveContext = new QuizFactoryDbContext(options);
        saveContext.Add(quiz);
        try
        {
            await saveContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            logger.LogWarning("Could not save quiz {QuizKind} for generation job {JobId}", quiz.Kind, quiz.GenerationJobId);
            return false;
        }
    }

    /// <inheritdoc/>
    public async Task<QuizDetailsDto?> ReadEditorQuizAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await (from quiz in db.Set<Quiz>().AsNoTracking()
                            where quiz.Id == id
                            join topic in db.Set<Topic>() on quiz.TopicId equals topic.Id
                            join source in db.Set<SourceSnapshot>() on new { quiz.TopicId, Id = quiz.SourceSnapshotId } equals new { source.TopicId, source.Id }
                            select new
                            {
                                quiz.Id,
                                quiz.Kind,
                                quiz.Status,
                                quiz.Version,
                                quiz.SourceSnapshotId,
                                quiz.TopicId,
                                topic.Title,
                                source.Url,
                                source.Fragments,
                                source.Images,
                                Questions = quiz.Questions.OrderBy(question => question.Position)
                                    .Select(question => new { question.Id, question.Content, question.IsEnabled }).ToArray()
                            }).SingleOrDefaultAsync(cancellationToken);
        if (result is null)
            return null;

        var fragments = result.Fragments.ToDictionary(fragment => fragment.Id);
        var images = result.Images.ToDictionary(image => image.Id);
        var questions = result.Questions.Select(question =>
        {
            var content = question.Content;
            var fragment = fragments[content.FragmentId];
            var image = content.ImageId is { } imageId ? images[imageId] : null;
            return new QuizQuestionDto(question.Id, content.Text, content.Options.Select(option => new AnswerOptionDto(option.Text, option.IsCorrect)).ToArray(),
                content.Difficulty, content.Mechanic.ToString(), question.IsEnabled, new QuizFragmentDto(fragment.Id, fragment.Number, fragment.Text),
                content.EvidenceQuote, image is null ? null : new QuizImageDto(image.Id, image.Url, image.Description, image.Author, image.License, image.FilePage));
        }).ToArray();
        return new QuizDetailsDto(result.Id, result.Kind.ToString(), result.Status.ToString(), result.Version, new QuizTopicDto(result.TopicId, result.Title),
            new QuizSourceSnapshotDto(result.SourceSnapshotId, result.Url), questions);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<QuizSummaryDto>> ListEditorQuizzesAsync(Guid topicId, CancellationToken cancellationToken)
    {
        var results = await (from quiz in db.Set<Quiz>().AsNoTracking()
                             where quiz.TopicId == topicId
                             join job in db.Set<GenerationJob>() on quiz.GenerationJobId equals (Guid?)job.Id into jobs
                             from job in jobs.DefaultIfEmpty()
                             select new { quiz.Id, quiz.Kind, quiz.Status, QueuedAt = (DateTimeOffset?)job.QueuedAt })
            .OrderBy(item => item.QueuedAt == null).ThenByDescending(item => item.QueuedAt).ThenBy(item => item.Kind).ThenBy(item => item.Id)
            .ToArrayAsync(cancellationToken);
        return results.Select(item => new QuizSummaryDto(item.Id, item.Kind.ToString(), item.Status.ToString(), item.QueuedAt)).ToArray();
    }

    /// <inheritdoc/>
    public Task<SourceSnapshot?> GetSourceSnapshotAsync(Guid topicId, Guid snapshotId, CancellationToken cancellationToken) =>
        db.Set<SourceSnapshot>().AsNoTracking().SingleOrDefaultAsync(source => source.TopicId == topicId && source.Id == snapshotId, cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<PlayQuizDto>> ListReadyAsync(CancellationToken cancellationToken)
    {
        var rows = await (from quiz in db.Set<Quiz>().AsNoTracking()
                          where quiz.Status == QuizStatus.ReadyForPublication
                          join topic in db.Set<Topic>() on quiz.TopicId equals topic.Id
                          orderby topic.Title, quiz.Kind, quiz.Id
                          select new { quiz.Id, quiz.Kind, topic.Title, QuestionCount = quiz.Questions.Count(question => question.IsEnabled) })
            .ToArrayAsync(cancellationToken);
        return rows.Select(row => new PlayQuizDto(row.Id, row.Kind.ToString(), row.Title, row.QuestionCount)).ToArray();
    }

    /// <inheritdoc/>
    public Task<Uri> GetOriginalSourceUrlAsync(Guid quizId, CancellationToken cancellationToken) =>
        (from quiz in db.Set<Quiz>().AsNoTracking()
         where quiz.Id == quizId
         join source in db.Set<SourceSnapshot>() on new { quiz.TopicId, Id = quiz.SourceSnapshotId } equals new { source.TopicId, source.Id }
         select source.Url).SingleAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<(QuizKind QuizKind, string TopicTitle)> GetAdaptationDetailsAsync(Guid quizId, CancellationToken cancellationToken)
    {
        var details = await (from quiz in db.Set<Quiz>().AsNoTracking()
                             where quiz.Id == quizId
                             join topic in db.Set<Topic>().AsNoTracking() on quiz.TopicId equals topic.Id
                             select new { quiz.Kind, topic.Title }).SingleAsync(cancellationToken);
        return (details.Kind, details.Title);
    }

    /// <inheritdoc/>
    public async Task<bool> SaveEditorChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    /// <summary>
    /// Добавляет викторину в контекст
    /// </summary>
    public void Add(Quiz quiz) => db.Add(quiz);
}
