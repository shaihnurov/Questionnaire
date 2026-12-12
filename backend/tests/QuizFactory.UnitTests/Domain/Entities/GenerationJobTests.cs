using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Tests.Domain;

namespace QuizFactory.UnitTests.Domain.Entities;

/// <summary>
/// Проверяет этапы и ошибки генерации
/// </summary>
public sealed class GenerationJobTests
{
    /// <summary>
    /// Проверяет порядок этапов, ошибку и повтор с первого этапа
    /// </summary>
    [Fact]
    public void GenerationRestartsFromFirstStage()
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var job = new GenerationJob(topic.Id);
        Assert.Throws<InvalidOperationException>(job.Validated);

        job.Start();
        job.SourcesFetched(source);
        Assert.Equal(GenerationStage.Generating, job.Stage);
        for (var index = 0; index < 5; index++)
        {
            Assert.Equal(index, job.CompletedQuizzes);
            job.RecordQuiz();
        }
        job.Generated();
        job.Fail("Ошибка проверки");
        Assert.Equal(GenerationStage.Validating, job.Stage);
        Assert.Equal(GenerationState.Failed, job.State);
        Assert.Equal("Ошибка проверки", job.Error);
        Assert.Throws<InvalidOperationException>(job.Validated);

        Assert.Equal(5, job.CompletedQuizzes);
        job.Retry();
        Assert.Equal(0, job.CompletedQuizzes);
        Assert.Null(job.Error);
        Assert.Equal(GenerationStage.FetchingSources, job.Stage);
        Assert.Equal(GenerationState.Pending, job.State);
        job.Start();
        job.SourcesFetched(source);
        foreach (var _ in Enum.GetValues<QuizKind>())
            job.RecordQuiz();
        job.Generated();
        job.Validated();
        var quizzes = Enum.GetValues<QuizKind>().Select(kind => DomainFixture.CreateQuiz(source, kind, job.Id)).ToArray();
        Assert.Throws<ArgumentException>(() => job.Complete(source, quizzes[..4]));
        job.Complete(source, quizzes);
        Assert.Equal(GenerationState.Completed, job.State);
        Assert.Throws<InvalidOperationException>(() => job.Retry());
    }

    /// <summary>
    /// Проверяет ошибку подготовки источника без изображений
    /// </summary>
    [Fact]
    public void GenerationFailsAtSourceStageWithoutImages()
    {
        var (topic, source) = DomainFixture.CreateTopic(withImage: false);
        var job = new GenerationJob(topic.Id);
        job.Start();
        job.SourcesFetched(source);

        Assert.Equal(GenerationStage.FetchingSources, job.Stage);
        Assert.Contains("at least four images", job.Error);
        Assert.Equal(GenerationState.Failed, job.State);
    }
}
