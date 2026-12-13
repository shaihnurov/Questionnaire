using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Tests.Domain;

namespace QuizFactory.UnitTests.Domain.Entities;

/// <summary>
/// Проверяет адаптацию игрока после завершения попытки
/// </summary>
public sealed class PlayerAdaptationTests
{
    /// <summary>
    /// Проверяет подсчёт результата и адаптацию по завершённой попытке
    /// </summary>
    [Theory]
    [InlineData(3, 75, 3, AdaptationSignal.HighScore)]
    [InlineData(2, 50, 2, AdaptationSignal.NeutralScore)]
    [InlineData(1, 25, 1, AdaptationSignal.LowScore)]
    public void AppliesInclusiveThresholdsAndRecordsEveryFinishedAttempt(int correct, int percent, int level, AdaptationSignal signal)
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source);
        quiz.MarkReady();
        var attempt = new Attempt(Guid.NewGuid(), quiz, source);
        var adaptation = new PlayerAdaptation(attempt.PlayerId);
        Assert.Throws<InvalidOperationException>(() => adaptation.ApplyAttempt(attempt, quiz.Kind, topic.Title, DomainFixture.Now));
        Finish(attempt, Enumerable.Range(0, Attempt.QuestionLimit).Select(index => index < correct));

        adaptation.ApplyAttempt(attempt, quiz.Kind, topic.Title, DomainFixture.Now);
        var entry = Assert.Single(adaptation.Events);
        Assert.Equal(level, adaptation.StartingDifficulty);
        Assert.Equal(signal, entry.Signal);
        Assert.Equal(attempt.Id, entry.AttemptId);
        Assert.Equal(topic.Title, entry.TopicTitle);
        Assert.Equal(quiz.Kind, entry.QuizKind);
        Assert.Equal(percent, entry.ScorePercent);
        Assert.Equal(DomainFixture.Now, entry.OccurredAt);
        Assert.Equal(2, entry.OldValue);
        Assert.Equal(level, entry.NewValue);
        Assert.Contains($"{percent}%", entry.Reason);
    }

    /// <summary>
    /// Проверяет штрафы в процентах и включительный нижний порог
    /// </summary>
    [Theory]
    [InlineData(QuizKind.MixedChallenge, 200, 500, AdaptationSignal.LowScore)]
    [InlineData(QuizKind.PictureGuess, 400, 600, AdaptationSignal.NeutralScore)]
    [InlineData(QuizKind.TrueOrFalse, 250, 400, AdaptationSignal.NeutralScore)]
    public void UsesFinalScoreAfterPenalties(QuizKind kind, int score, int maximum, AdaptationSignal signal)
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source, kind);
        quiz.MarkReady();
        var attempt = new Attempt(Guid.NewGuid(), quiz, source);
        var adaptation = new PlayerAdaptation(attempt.PlayerId);
        bool[] correct = kind switch
        {
            QuizKind.MixedChallenge => [true, false, true, false],
            QuizKind.PictureGuess => [true, true, true, true],
            _ => [true, true, true, false]
        };
        Finish(attempt, correct, reveal: kind == QuizKind.PictureGuess);

        adaptation.ApplyAttempt(attempt, quiz.Kind, topic.Title, DomainFixture.Now);

        Assert.Equal(score, attempt.Score);
        Assert.Equal(maximum, attempt.GetMaximumScore());
        var entry = Assert.Single(adaptation.Events);
        Assert.Equal(signal, entry.Signal);
        Assert.Equal(100m * score / maximum, entry.ScorePercent);
    }

    /// <summary>
    /// Проверяет границы и однократное применение попытки даже после сброса
    /// </summary>
    [Theory]
    [InlineData(true, 3, "maximum")]
    [InlineData(false, 1, "minimum")]
    public void RecordsAttemptsAtBoundsButNeverReprocessesAnAttempt(bool correct, int bound, string reason)
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source);
        quiz.MarkReady();
        var playerId = Guid.NewGuid();
        var adaptation = new PlayerAdaptation(playerId);
        var first = new Attempt(playerId, quiz, source);
        var second = new Attempt(playerId, quiz, source);
        Finish(first, Enumerable.Repeat(correct, Attempt.QuestionLimit));
        Finish(second, Enumerable.Repeat(correct, Attempt.QuestionLimit));

        adaptation.ApplyAttempt(first, quiz.Kind, topic.Title, DomainFixture.Now);
        adaptation.ApplyAttempt(second, quiz.Kind, topic.Title, DomainFixture.Now);
        adaptation.ApplyAttempt(second, quiz.Kind, topic.Title, DomainFixture.Now);

        Assert.Equal(2, adaptation.Events.Count);
        var entry = Assert.Single(adaptation.Events, item => item.AttemptId == second.Id);
        Assert.Equal(bound, entry.OldValue);
        Assert.Equal(bound, entry.NewValue);
        Assert.Contains(reason, entry.Reason);

        adaptation.Reset();
        adaptation.ApplyAttempt(second, quiz.Kind, topic.Title, DomainFixture.Now);

        Assert.Equal(2, adaptation.StartingDifficulty);
        Assert.Empty(adaptation.Events);
    }

    /// <summary>
    /// Завершает попытку ответами нужной правильности
    /// </summary>
    private static void Finish(Attempt attempt, IEnumerable<bool> correct, bool reveal = false)
    {
        foreach (var answer in correct)
        {
            var served = attempt.ServeNext();
            if (reveal)
                attempt.RevealImage(served.QuestionId);

            var options = attempt.Pool.Single(question => question.QuestionId == served.QuestionId).Options;
            var option = Enumerable.Range(0, options.Length).First(index => options[index].IsCorrect == answer);
            attempt.Answer(served.QuestionId, option);
        }
    }
}
