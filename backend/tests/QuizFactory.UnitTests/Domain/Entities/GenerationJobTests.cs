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
}
