using System.Collections.Immutable;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Persistence.Demo;

/// <summary>
/// Данные файла демонстрационной темы
/// </summary>
internal sealed record DemoSeed(string Attribution, DemoSeed.TopicData Topic, DemoSeed.SnapshotData Snapshot, DemoSeed.QuizData[] Quizzes)
{
    /// <summary>
    /// Сохраняет тему, её исходные материалы и редакторские данные
    /// </summary>
    public static DemoSeed From(string attribution, Topic topic, SourceSnapshot snapshot, IEnumerable<Quiz> quizzes) =>
        new(attribution, new(topic.Id, topic.Title, topic.Rank, topic.Version, topic.WikipediaPageId, topic.SourceUrl, topic.Summary,
            topic.RankingDay, topic.IsTrending, topic.ViewHistory),
            new(snapshot.Id, snapshot.Url, snapshot.RetrievedAt, snapshot.Fragments, snapshot.Images),
            quizzes.Select(quiz => new QuizData(quiz.Id, quiz.Kind, quiz.Status, quiz.Version, quiz.Questions.Select(question =>
                new QuestionData(question.Id, question.Position, question.IsEnabled, question.Content)).ToArray())).ToArray());

    /// <summary>
    /// Восстанавливает граф с сохранёнными идентификаторами и статусами
    /// </summary>
    public (Topic Topic, Quiz[] Quizzes) Restore()
    {
        var source = new SourceSnapshot(Snapshot.Id, Topic.Id, Snapshot.Url, Snapshot.RetrievedAt, Snapshot.Fragments, Snapshot.Images);
        var topic = new Topic(source, Topic.Title, Topic.Rank, Topic.Version, Topic.WikipediaPageId, Topic.SourceUrl, Topic.Summary,
            Topic.RankingDay, Topic.IsTrending, Topic.ViewHistory);
        var quizzes = Quizzes.Select(quiz => new Quiz(quiz.Id, source, quiz.Kind, quiz.Status, quiz.Version,
            quiz.Questions.Select(question => new Question(question.Id, question.Position, question.Content, question.IsEnabled)))).ToArray();
        return (topic, quizzes);
    }

    /// <summary>
    /// Сохранённые поля темы и данные рейтинга
    /// </summary>
    internal sealed record TopicData(Guid Id, string Title, int Rank, long Version, long? WikipediaPageId, Uri? SourceUrl, string? Summary,
        DateOnly? RankingDay, bool IsTrending, ImmutableArray<DailyViews> ViewHistory);

    /// <summary>
    /// Ревизия статьи, фрагменты и изображения
    /// </summary>
    internal sealed record SnapshotData(Guid Id, Uri Url, DateTimeOffset RetrievedAt, ImmutableArray<SourceFragment> Fragments, ImmutableArray<SourceImage> Images);

    /// <summary>
    /// Редакторское состояние и пул одной викторины
    /// </summary>
    internal sealed record QuizData(Guid Id, QuizKind Kind, QuizStatus Status, long Version, QuestionData[] Questions);

    /// <summary>
    /// Вопрос с вариантами ответа, доказательством и доступностью
    /// </summary>
    internal sealed record QuestionData(Guid Id, int Position, bool IsEnabled, QuestionContent Content);
}
