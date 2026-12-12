using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Domain.Exceptions;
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
        var insufficient = Assert.Throws<InsufficientEnabledQuestionsException>(quiz.MarkReady);
        Assert.Equal(4, insufficient.RequiredEnabledQuestions);
        Assert.Equal(3, insufficient.EnabledQuestions);
    }

    /// <summary>
    /// Проверяет, что невалидный вопрос не меняет квиз
    /// </summary>
    [Theory]
    [InlineData("evidence")]
    [InlineData("duplicate")]
    [InlineData("answers")]
    [InlineData("no_correct_answer")]
    [InlineData("option_count")]
    [InlineData("empty_option")]
    [InlineData("empty_text")]
    [InlineData("duplicate_words")]
    [InlineData("fragment")]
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
            "no_correct_answer" => original with { Options = original.Options.SetItem(0, new AnswerOption("A", false)) },
            "option_count" => original with { Options = original.Options.RemoveAt(0) },
            "empty_option" => original with { Options = original.Options.SetItem(1, new AnswerOption("  ", false)) },
            "empty_text" => original with { Text = "  " },
            "duplicate_words" => original with { Options = [new("Red fox", true), new("fox red", false), new("C", false), new("D", false)] },
            "fragment" => original with { FragmentId = Guid.NewGuid() },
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
    /// Проверяет, что готовность увеличивает версию ровно один раз
    /// </summary>
    [Fact]
    public void MarkingReadyIncrementsVersionOnlyOnTransition()
    {
        var (_, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source);
        var initialVersion = quiz.Version;

        quiz.MarkReady();
        Assert.Equal(QuizStatus.ReadyForPublication, quiz.Status);
        Assert.Equal(initialVersion + 1, quiz.Version);

        quiz.MarkReady();
        Assert.Equal(initialVersion + 1, quiz.Version);
    }

    /// <summary>
    /// Разрешает сменить правильный ответ одного утверждения, сохраняя подписи и порядок
    /// </summary>
    [Fact]
    public void EditsTrueFalseWithoutRebalancingThePool()
    {
        var (_, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source, QuizKind.TrueOrFalse);
        var question = quiz.Questions.First();
        var original = question.Content;
        var changed = original with { Options = [new("True", false), new("False", true)] };

        Assert.Throws<ArgumentException>(() => quiz.EditQuestion(question.Id, source, changed with { Options = [new("Yes", false), new("False", true)] }));
        Assert.Throws<ArgumentException>(() => quiz.EditQuestion(question.Id, source, changed with { Options = [new("False", true), new("True", false)] }));
        Assert.Equal(0, quiz.Version);

        quiz.EditQuestion(question.Id, source, changed);
        Assert.Equal(changed, question.Content);
        Assert.Equal(2, quiz.Questions.Count(item => item.Content.Options[0].IsCorrect));
        Assert.Equal(QuizStatus.Editing, quiz.Status);
        Assert.Equal(1, quiz.Version);

        var unbalancedPool = DomainFixture.Pool(source, QuizKind.TrueOrFalse);
        unbalancedPool[0] = changed;
        Assert.Throws<ArgumentException>(() => new Quiz(source, QuizKind.TrueOrFalse, unbalancedPool));
    }

    /// <summary>
    /// Проверяет пороги раскрытия ответа, границы слов и исключение служебных слов
    /// </summary>
    [Theory]
    [InlineData(QuizKind.QuickFacts, "Yamaha Winter Concert", "What WINTER concert was held?", false)]
    [InlineData(QuizKind.QuickFacts, "Yamaha Winter Concert", "What WINTER concert did Yamaha hold?", true)]
    [InlineData(QuizKind.PictureGuess, "Yamaha Winter Concert", "What WINTER concert was held?", true)]
    [InlineData(QuizKind.PictureGuess, "Yamaha Winter Concert", "What WINTER event was held in winter?", false)]
    [InlineData(QuizKind.QuickFacts, "Wolf", "Is it a WOLF?", true)]
    [InlineData(QuizKind.QuickFacts, "Winter Concert", "What concert was held?", true)]
    [InlineData(QuizKind.PictureGuess, "Wolf", "Is it a wolfhound?", false)]
    [InlineData(QuizKind.PictureGuess, "From Rome 2023", "What happened from 2023 onward?", false)]
    [InlineData(QuizKind.PictureGuess, "Ice", "Is it ice?", false)]
    public void ChecksDistinctSignificantAnswerWords(QuizKind kind, string answer, string stem, bool rejected)
    {
        var (_, source) = DomainFixture.CreateTopic();
        var original = DomainFixture.Pool(source, kind)[0];
        var question = original with { Text = stem, Options = original.Options.SetItem(0, new AnswerOption(answer, true)) };
        if (rejected)
            Assert.Throws<AnswerLeakException>(() => Quiz.ValidateQuestion(source, question));
        else
            Quiz.ValidateQuestion(source, question);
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
