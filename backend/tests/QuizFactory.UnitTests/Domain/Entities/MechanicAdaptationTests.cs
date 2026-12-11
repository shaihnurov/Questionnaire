using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Tests.Domain;

namespace QuizFactory.UnitTests.Domain.Entities;

/// <summary>
/// Проверяет применение сигналов адаптации механик
/// </summary>
public sealed class MechanicAdaptationTests
{
    /// <summary>
    /// Проверяет, что повторные сигналы после переключения не меняют веса до сброса
    /// </summary>
    [Fact]
    public void MechanicSignalsApplyOncePerSourceUntilReset()
    {
        var (_, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source, QuizKind.MixedChallenge);
        var question = quiz.Questions.First();
        var adaptation = new MechanicAdaptation();

        quiz.SetQuestionEnabled(question.Id, false);
        adaptation.ApplyQuestionDisabled(quiz, question.Id, DomainFixture.Now);
        var disabled = Assert.Single(adaptation.Events);
        Assert.Equal(AdaptationSourceType.Question, disabled.SourceType);
        Assert.Equal(question.Id, disabled.SourceId);
        Assert.Equal(0.9m, adaptation.MultipleChoiceWeight);

        quiz.MarkReady();
        adaptation.ApplyQuizReady(quiz, DomainFixture.Now);
        Assert.Equal(3, adaptation.Events.Count(item => item.SourceType == AdaptationSourceType.Quiz && item.SourceId == quiz.Id));
        quiz.SetQuestionEnabled(question.Id, true);
        quiz.SetQuestionEnabled(question.Id, false);
        adaptation.ApplyQuestionDisabled(quiz, question.Id, DomainFixture.Now);
        quiz.MarkReady();
        adaptation.ApplyQuizReady(quiz, DomainFixture.Now);
        Assert.Equal(4, adaptation.Events.Count);
        Assert.Equal(1m, adaptation.MultipleChoiceWeight);

        adaptation.Reset();
        Assert.Empty(adaptation.Events);
        adaptation.ApplyQuestionDisabled(quiz, question.Id, DomainFixture.Now);
        adaptation.ApplyQuizReady(quiz, DomainFixture.Now);
        Assert.Equal(4, adaptation.Events.Count);
        Assert.Equal(1.1m, adaptation.ImageRevealWeight);
    }

    /// <summary>
    /// Проверяет учёт сигнала на границе весов без повторного применения
    /// </summary>
    [Fact]
    public void MechanicSignalAtBoundIsConsumed()
    {
        var (_, source) = DomainFixture.CreateTopic();
        var adaptation = new MechanicAdaptation();
        var quizzes = Enumerable.Range(0, 6).Select(_ => DomainFixture.CreateQuiz(source)).ToArray();
        foreach (var quiz in quizzes)
        {
            quiz.MarkReady();
            adaptation.ApplyQuizReady(quiz, DomainFixture.Now);
        }

        var last = quizzes[^1];
        var entry = Assert.Single(adaptation.Events, item => item.SourceId == last.Id);
        Assert.Equal(1.5m, entry.OldValue);
        Assert.Equal(1.5m, entry.NewValue);
        var question = last.Questions.First();
        last.SetQuestionEnabled(question.Id, false);
        adaptation.ApplyQuestionDisabled(last, question.Id, DomainFixture.Now);
        last.MarkReady();
        adaptation.ApplyQuizReady(last, DomainFixture.Now);
        Assert.Equal(1.4m, adaptation.MultipleChoiceWeight);
        Assert.Equal(7, adaptation.Events.Count);
    }
}
