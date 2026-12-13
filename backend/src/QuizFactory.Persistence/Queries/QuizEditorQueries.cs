using Microsoft.EntityFrameworkCore;
using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Application.Features.Quizzes;
using QuizFactory.Domain.Entities;
using QuizFactory.Persistence.Context;

namespace QuizFactory.Persistence.Queries;

/// <summary>
/// Формирует представления викторин для редактора из PostgreSQL
/// </summary>
internal sealed class QuizEditorQueries(QuizFactoryDbContext db, ITopicRepository topics) : IQuizEditorQueries
{
    /// <inheritdoc/>
    public async Task<QuizDetailsDto?> ReadEditorQuizAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await db.Set<Quiz>().AsNoTracking().Where(quiz => quiz.Id == id)
            .Join(db.Set<Topic>(), quiz => quiz.TopicId, topic => topic.Id, (quiz, topic) => new
            {
                quiz.Id,
                quiz.Kind,
                quiz.Status,
                quiz.Version,
                quiz.SourceSnapshotId,
                quiz.TopicId,
                topic.Title,
                Questions = quiz.Questions.OrderBy(question => question.Position)
                    .Select(question => new { question.Id, question.Content, question.IsEnabled }).ToArray()
            }).SingleOrDefaultAsync(cancellationToken);
        if (result is null)
            return null;

        // Снимок неизменяемый, поэтому его JSON можно прочитать один раз отдельно от строк вопросов
        var source = await topics.GetSnapshotAsync(result.TopicId, result.SourceSnapshotId, cancellationToken);
        if (source is null)
            return null;

        var fragments = source.Fragments.ToDictionary(fragment => fragment.Id);
        var images = source.Images.ToDictionary(image => image.Id);
        var questions = result.Questions.Select(question =>
        {
            var content = question.Content;
            var fragment = fragments[content.FragmentId];
            var image = content.ImageId is { } imageId ? images[imageId] : null;
            return new QuizQuestionDto(question.Id, content.Text, [.. content.Options.Select(option => new AnswerOptionDto(option.Text, option.IsCorrect))],
                content.Difficulty, content.Mechanic.ToString(), question.IsEnabled, new QuizFragmentDto(fragment.Id, fragment.Number, fragment.Text),
                content.EvidenceQuote, image is null ? null : new QuizImageDto(image.Id, image.Url, image.Description, image.Author, image.License, image.FilePage));
        }).ToArray();
        return new QuizDetailsDto(result.Id, result.Kind.ToString(), result.Status.ToString(), result.Version, new QuizTopicDto(result.TopicId, result.Title),
            new QuizSourceSnapshotDto(source.Id, source.Url), questions);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<QuizSummaryDto>> ListEditorQuizzesAsync(Guid topicId, CancellationToken cancellationToken) =>
        await db.Set<Quiz>().AsNoTracking().Where(quiz => quiz.TopicId == topicId)
            .LeftJoin(db.Set<GenerationJob>(), quiz => quiz.GenerationJobId, job => (Guid?)job.Id,
                (quiz, job) => new { quiz.Id, quiz.Kind, quiz.Status, QueuedAt = (DateTimeOffset?)job!.QueuedAt })
            .OrderBy(item => item.QueuedAt == null).ThenByDescending(item => item.QueuedAt).ThenBy(item => item.Kind).ThenBy(item => item.Id)
            .Select(item => new QuizSummaryDto(item.Id, item.Kind.ToString(), item.Status.ToString(), item.QueuedAt))
            .ToArrayAsync(cancellationToken);
}
