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
    [InlineData(0, 0, 1, AdaptationSignal.LowScore)]
    [InlineData(2, 100, 1, AdaptationSignal.LowScore)]
    [InlineData(4, 400, 3, AdaptationSignal.HighScore)]
    public void AdaptsPlayerAfterFourAnswers(int correct, int expectedScore, int level, AdaptationSignal signal)
    {
        var (_, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source, QuizKind.TrueOrFalse);
        quiz.MarkReady();
        var attempt = new Attempt(Guid.NewGuid(), quiz, source);
        var adaptation = new PlayerAdaptation(attempt.PlayerId);
        Assert.Throws<InvalidOperationException>(() => adaptation.ApplyAttempt(attempt, DomainFixture.Now));

        for (var index = 0; index < Attempt.QuestionLimit; index++)
        {
            var served = attempt.ServeNext();
            var options = quiz.FindQuestion(served.QuestionId).Content.Options;
            attempt.Answer(served.QuestionId, options[0].IsCorrect == (index < correct) ? 0 : 1);
        }

        Assert.Equal(4, attempt.Served.Select(item => item.QuestionId).Distinct().Count());
        Assert.True(attempt.IsCompleted);
        Assert.Throws<InvalidOperationException>(attempt.ServeNext);
        Assert.Equal(expectedScore, attempt.Score);
        Assert.Equal(400, attempt.GetMaximumScore());

        adaptation.ApplyAttempt(attempt, DomainFixture.Now);
        var entry = Assert.Single(adaptation.Events);
        Assert.Equal(level, adaptation.StartingDifficulty);
        Assert.Equal(signal, entry.Signal);
        Assert.Equal(attempt.Id, entry.AttemptId);
        adaptation.Reset();
        Assert.Equal(2, adaptation.StartingDifficulty);
        Assert.Empty(adaptation.Events);
    }
}
