using Microsoft.EntityFrameworkCore;
using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Features.Play;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Persistence.Context;

namespace QuizFactory.Persistence.Queries;

/// <summary>
/// Формирует игровые представления викторин из PostgreSQL
/// </summary>
internal sealed class PlayQuizQueries(QuizFactoryDbContext db) : IPlayQuizQueries
{
    /// <inheritdoc/>
    public async Task<IReadOnlyList<PlayQuizDto>> ListReadyAsync(CancellationToken cancellationToken) =>
        await db.Set<Quiz>().AsNoTracking().Where(quiz => quiz.Status == QuizStatus.ReadyForPublication)
            .Join(db.Set<Topic>(), quiz => quiz.TopicId, topic => topic.Id, (quiz, topic) => new
            {
                quiz.Id,
                quiz.Kind,
                topic.Title,
                QuestionCount = quiz.Questions.Count(question => question.IsEnabled)
            })
            .OrderBy(item => item.Title).ThenBy(item => item.Kind).ThenBy(item => item.Id)
            .Select(item => new PlayQuizDto(item.Id, item.Kind.ToString(), item.Title, item.QuestionCount))
            .ToArrayAsync(cancellationToken);

    /// <inheritdoc/>
    public Task<Uri> GetOriginalSourceUrlAsync(Guid quizId, CancellationToken cancellationToken) =>
        db.Set<Quiz>().AsNoTracking().Where(quiz => quiz.Id == quizId)
            .Join(db.Set<SourceSnapshot>(), quiz => new { quiz.TopicId, Id = quiz.SourceSnapshotId }, source => new { source.TopicId, source.Id },
                (quiz, source) => source.Url)
            .SingleAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<(Uri SourceUrl, QuizKind QuizKind, string TopicTitle)> GetCompletionDetailsAsync(Guid quizId, CancellationToken cancellationToken)
    {
        var details = await db.Set<Quiz>().AsNoTracking().Where(quiz => quiz.Id == quizId)
            .Join(db.Set<SourceSnapshot>(), quiz => new { quiz.TopicId, Id = quiz.SourceSnapshotId }, source => new { source.TopicId, source.Id },
                (quiz, source) => new { quiz.TopicId, quiz.Kind, source.Url })
            .Join(db.Set<Topic>(), quiz => quiz.TopicId, topic => topic.Id, (quiz, topic) => new { quiz.Url, quiz.Kind, topic.Title })
            .SingleAsync(cancellationToken);
        return (details.Url, details.Kind, details.Title);
    }
}
