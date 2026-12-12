using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Domain.ValueObjects;
using QuizFactory.Tests.Domain;

namespace QuizFactory.UnitTests.Domain.Entities;

/// <summary>
/// Проверяет редактирование и проверку викторины
/// </summary>
public sealed class QuizTests
{
    /// <summary>
    /// Проверяет переходы, повтор операции и увеличение версии после правки дочерней сущности
    /// </summary>
    [Fact]
    public void QuizTransitionsAndVersions()
    {
        var (_, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source);
        var question = quiz.Questions.First();
        Assert.Equal(QuizStatus.Draft, quiz.Status);

        quiz.EditQuestion(question.Id, source, question.Content with { Text = "Правка" });
        Assert.Equal(QuizStatus.Editing, quiz.Status);
        Assert.Equal(1, quiz.Version);

        quiz.MarkReady();
        Assert.Equal(QuizStatus.ReadyForPublication, quiz.Status);
        quiz.MarkReady();
        quiz.EditQuestion(question.Id, source, question.Content);
        Assert.Equal(2, quiz.Version);
        Assert.Equal(QuizStatus.ReadyForPublication, quiz.Status);

        quiz.SetQuestionEnabled(question.Id, false);
        Assert.Equal(3, quiz.Version);
        Assert.Equal(QuizStatus.Editing, quiz.Status);
        Assert.False(question.IsEnabled);
        foreach (var other in quiz.Questions.Skip(1).Take(2))
            quiz.SetQuestionEnabled(other.Id, false);
        Assert.Throws<InvalidOperationException>(quiz.MarkReady);
    }

    /// <summary>
    /// Проверяет, что невалидный вопрос не меняет квиз
    /// </summary>
    [Theory]
    [InlineData("evidence")]
    [InlineData("duplicate")]
    [InlineData("answers")]
    [InlineData("difficulty")]
    [InlineData("image")]
    [InlineData("mechanic")]
    public void RejectsInvalidQuestion(string defect)
    {
        var (_, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source);
        var question = quiz.Questions.First();
        var original = question.Content;
        var invalid = defect switch
        {
            "evidence" => original with { EvidenceQuote = "выдуманная цитата" },
            "duplicate" => original with { Options = original.Options.SetItem(1, new AnswerOption(" a ", false)) },
            "answers" => original with { Options = original.Options.SetItem(1, new AnswerOption("B", true)) },
            "difficulty" => original with { Difficulty = 3 },
            "image" => original with { ImageId = Guid.NewGuid() },
            "mechanic" => original with { Mechanic = Mechanic.ImageReveal, ImageId = source.Images[0].Id },
            _ => throw new ArgumentOutOfRangeException(nameof(defect))
        };

        Assert.Throws<ArgumentException>(() => quiz.EditQuestion(question.Id, source, invalid));
        Assert.Same(original, question.Content);
        Assert.Equal(0, quiz.Version);
    }

    /// <summary>
    /// Проверяет границу длины правильного ответа без учёта регистра
    /// </summary>
    [Theory]
    [InlineData(QuizKind.QuickFacts)]
    [InlineData(QuizKind.PictureGuess)]
    public void RejectsOnlyAnswersLongerThanFiveCharactersInQuestionText(QuizKind kind)
    {
        var (_, source) = DomainFixture.CreateTopic();
        var original = DomainFixture.Pool(source, kind)[0];
        var question = original with { Text = "Is it PLANET Earth?" };
        Quiz.ValidateQuestion(source, question);
        Quiz.ValidateQuestion(source, question with { Options = original.Options.SetItem(0, new AnswerOption(" Earth ", true)) });
        var invalid = question with { Options = original.Options.SetItem(0, new AnswerOption("Planet", true)) };
        var error = Assert.Throws<ArgumentException>(() => Quiz.ValidateQuestion(source, invalid));
        Assert.Contains("contains the correct answer", error.Message);
    }

    /// <summary>
    /// Проверяет отказ при неверной ссылке на изображение или неполном пуле
    /// </summary>
    [Fact]
    public void RejectsForeignImageAndIncompletePool()
    {
        var (_, source) = DomainFixture.CreateTopic();
        var pool = DomainFixture.Pool(source, QuizKind.PictureGuess);
        Assert.Throws<ArgumentException>(() => new Quiz(source, QuizKind.PictureGuess, pool.Take(3)));
        pool[0] = pool[0] with { ImageId = Guid.NewGuid() };
        Assert.Throws<ArgumentException>(() => new Quiz(source, QuizKind.PictureGuess, pool));
    }
    /// <summary>
    /// Проверяет, что наличие всех механик не заменяет равное распределение
    /// </summary>
    [Fact]
    public void MixedChallengeRejectsUnevenMechanicCounts()
    {
        var (_, source) = DomainFixture.CreateTopic();
        var pool = DomainFixture.Pool(source, QuizKind.MixedChallenge);
        pool[1] = pool[0] with { Text = pool[1].Text };

        Assert.Throws<ArgumentException>(() => new Quiz(source, QuizKind.MixedChallenge, pool));
    }

    /// <summary>
    /// Проверяет размер пула, баланс и уникальность изображений
    /// </summary>
    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void AcceptsBalancedPictures(int count)
    {
        var (_, source) = DomainFixture.CreateTopic();
        var pool = DomainFixture.Pool(source, QuizKind.PictureGuess).Take(count).Select((q, i) => q with { Difficulty = i % 3 + 1 }).ToArray();
        Assert.Equal(count, new Quiz(source, QuizKind.PictureGuess, pool).Questions.Count);
        Assert.Throws<ArgumentException>(() => new Quiz(source, QuizKind.PictureGuess, pool.Concat(pool)));
        pool[0] = pool[0] with { ImageId = pool[1].ImageId };
        Assert.Throws<ArgumentException>(() => new Quiz(source, QuizKind.PictureGuess, pool));
        Assert.Throws<ArgumentException>(() => new Quiz(source, QuizKind.QuickFacts, DomainFixture.Pool(source).Take(5)));
        Assert.True(Quiz.ContainsQuote("One   two.", " One\ntwo. "));
        Assert.False(Quiz.ContainsQuote("One two.", "one two."));
        Assert.False(Quiz.ContainsQuote("One two.", "One two!"));
    }
}
