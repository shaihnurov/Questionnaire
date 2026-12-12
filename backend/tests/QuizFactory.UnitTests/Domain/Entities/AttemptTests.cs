using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Tests.Domain;

namespace QuizFactory.UnitTests.Domain.Entities;

/// <summary>
/// Проверяет выдачу вопросов и начисление очков
/// </summary>
public sealed class AttemptTests
{
    /// <summary>
    /// Проверяет неизменяемость снимка, обе сложности и выбор при равном расстоянии
    /// </summary>
    [Fact]
    public void AttemptChoosesEasierOnTieAndKeepsSnapshot()
    {
        var (_, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source);
        var questions = quiz.Questions.ToArray();
        quiz.SetQuestionEnabled(questions[2].Id, false);
        quiz.SetQuestionEnabled(questions[3].Id, false);
        Assert.Throws<InvalidOperationException>(() => new Attempt(Guid.NewGuid(), quiz, source));
        quiz.MarkReady();

        var attempt = new Attempt(Guid.NewGuid(), quiz, source);
        var content = questions[0].Content;
        quiz.EditQuestion(questions[0].Id, source, content with
        {
            Text = "Новый текст",
            Options = content.Options.SetItem(0, content.Options[0] with { IsCorrect = false }).SetItem(1, content.Options[1] with { IsCorrect = true })
        });
        var first = attempt.ServeNext();
        Assert.Equal(questions[0].Id, first.QuestionId);
        Assert.Equal(2, first.TargetDifficulty);
        Assert.Equal(1, first.ServedDifficulty);
        Assert.Equal("Вопрос 1", attempt.Pool[0].Text);
        Assert.Throws<InvalidOperationException>(() => attempt.RevealImage(first.QuestionId));
        Assert.Throws<InvalidOperationException>(attempt.ServeNext);
        Assert.Throws<ArgumentOutOfRangeException>(() => attempt.Answer(first.QuestionId, 4));
        Assert.Equal(100, attempt.Answer(first.QuestionId, 0));
        Assert.Throws<InvalidOperationException>(() => attempt.Answer(first.QuestionId, 0));
        Assert.Equal(3, attempt.ServeNext().ServedDifficulty);

        quiz.SetQuestionEnabled(questions[1].Id, false);
        quiz.SetQuestionEnabled(questions[2].Id, true);
        quiz.MarkReady();
        var nextAttempt = new Attempt(Guid.NewGuid(), quiz, source);
        Assert.Equal("Новый текст", nextAttempt.Pool[0].Text);
        Assert.True(nextAttempt.Pool[0].Options[1].IsCorrect);
        Assert.Contains(attempt.Pool, question => question.QuestionId == questions[1].Id);
        Assert.DoesNotContain(nextAttempt.Pool, question => question.QuestionId == questions[1].Id);
        Assert.Contains(nextAttempt.Pool, question => question.QuestionId == questions[2].Id);
    }

    /// <summary>
    /// Проверяет начисление по счётчику дополнительных раскрытий
    /// </summary>
    [Theory]
    [InlineData(0, 150)]
    [InlineData(1, 100)]
    [InlineData(2, 50)]
    [InlineData(4, 50)]
    public void ImageScoreUsesRecordedReveals(int reveals, int expected)
    {
        var (_, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source, QuizKind.PictureGuess);
        quiz.MarkReady();
        var attempt = new Attempt(Guid.NewGuid(), quiz, source);
        var served = attempt.ServeNext();
        Assert.Equal(source.Images[0], attempt.Pool.First().Image);

        for (var index = 0; index < reveals; index++)
            attempt.RevealImage(served.QuestionId);

        Assert.Equal(reveals, served.RevealCount);
        Assert.Equal(expected, attempt.Answer(served.QuestionId, 0));
        Assert.Throws<InvalidOperationException>(() => attempt.RevealImage(served.QuestionId));
    }
}
