using QuizFactory.Domain;
using QuizFactory.Tests;

namespace QuizFactory.UnitTests;

/// <summary>
/// Проверяет инварианты доменных агрегатов
/// </summary>
public sealed class DomainTests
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
    /// Проверяет отказ при неверной ссылке на изображение или неполном пуле
    /// </summary>
    [Fact]
    public void RejectsForeignImageAndIncompletePool()
    {
        var (_, source) = DomainFixture.CreateTopic();
        var pool = DomainFixture.Pool(source, QuizKind.PictureGuess);
        Assert.Throws<ArgumentException>(() => new Quiz(source, QuizKind.PictureGuess, pool.Take(5)));
        pool[0] = pool[0] with { ImageId = Guid.NewGuid() };
        Assert.Throws<ArgumentException>(() => new Quiz(source, QuizKind.PictureGuess, pool));
    }

    /// <summary>
    /// Проверяет порядок этапов, ошибку и повтор с контрольной точки
    /// </summary>
    [Fact]
    public void GenerationResumesFromFailedStage()
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var job = new GenerationJob(topic.Id);
        Assert.Throws<InvalidOperationException>(() => job.Validated("преждевременная проверка"));

        job.SourcesFetched(source);
        Assert.Equal(GenerationStage.Generating, job.Stage);
        job.Generated("результат генерации");
        job.Fail("Ошибка проверки");
        Assert.Equal(GenerationStage.Validating, job.Stage);
        Assert.Equal("результат генерации", job.Checkpoint);
        Assert.Equal("Ошибка проверки", job.Error);
        Assert.Throws<InvalidOperationException>(() => job.Validated("результат проверки"));

        job.Retry();
        Assert.Null(job.Error);
        Assert.Equal(GenerationStage.Validating, job.Stage);
        job.Validated("результат проверки");
        var quizzes = Enum.GetValues<QuizKind>().Select(kind => DomainFixture.CreateQuiz(source, kind)).ToArray();
        Assert.Throws<ArgumentException>(() => job.Complete(quizzes[..4]));
        job.Complete(quizzes);
        Assert.True(job.IsCompleted);
        Assert.Throws<InvalidOperationException>(job.Retry);
    }

    /// <summary>
    /// Проверяет ошибку подготовки источника без изображений
    /// </summary>
    [Fact]
    public void GenerationFailsAtSourceStageWithoutImages()
    {
        var (topic, source) = DomainFixture.CreateTopic(withImage: false);
        var job = new GenerationJob(topic.Id);
        job.SourcesFetched(source);

        Assert.Equal(GenerationStage.FetchingSources, job.Stage);
        Assert.Contains("нет изображений", job.Error);
        Assert.False(job.IsCompleted);
    }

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
        quiz.EditQuestion(questions[0].Id, source, questions[0].Content with { Text = "Новый текст" });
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
            attempt.Answer(served.QuestionId, index < correct ? 0 : 1);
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
        Assert.Equal(attempt.Id, entry.SourceId);
        Assert.Equal(AdaptationSourceType.Attempt, entry.SourceType);
        adaptation.Reset();
        Assert.Equal(2, adaptation.StartingDifficulty);
        Assert.Empty(adaptation.Events);
    }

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
