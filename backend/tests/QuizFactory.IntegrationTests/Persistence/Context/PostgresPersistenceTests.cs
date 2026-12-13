using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Persistence.Context;
using QuizFactory.Tests.Domain;

namespace QuizFactory.IntegrationTests.Persistence.Context;

/// <summary>
/// Проверяет схемы и репозитории на PostgreSQL
/// </summary>
public sealed class PostgresPersistenceTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    /// <summary>
    /// Проверяет миграцию на старте, сохранение графа и повторный запуск
    /// </summary>
    [Fact]
    public async Task SavesTopicAndQuizAcrossApiRestarts()
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source, QuizKind.MixedChallenge);
        await SaveTopicAndQuizAsync(topic, quiz);

        await using var restarted = fixture.CreateFactory();
        using var client = restarted.CreateClient();
        using var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        await using var scope = restarted.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<QuizFactoryDbContext>();
        Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges());

        var storedTopic = await services.GetRequiredService<ITopicRepository>().GetAsync(topic.Id, default);
        Assert.NotNull(storedTopic);
        Assert.Equal(topic.Title, storedTopic.Title);
        Assert.Equal(topic.ViewHistory.AsEnumerable(), storedTopic.ViewHistory.AsEnumerable());
        var storedSource = Assert.Single(storedTopic.Snapshots);
        Assert.Equal(source.Url, storedSource.Url);
        Assert.Equal(source.RetrievedAt, storedSource.RetrievedAt);
        Assert.Equal(source.Fragments.AsEnumerable(), storedSource.Fragments.AsEnumerable());
        Assert.Equal(source.Images.AsEnumerable(), storedSource.Images.AsEnumerable());

        var storedQuiz = Assert.Single(await services.GetRequiredService<IQuizRepository>().GetByTopicAsync(topic.Id, default));
        Assert.Equal(quiz.Id, storedQuiz.Id);
        Assert.Equal(source.Id, storedQuiz.SourceSnapshotId);
        Assert.Equal(quiz.Questions.Select(question => question.Id), storedQuiz.Questions.Select(question => question.Id));
        Assert.Equal(quiz.Questions.Select(question => question.Content.Text), storedQuiz.Questions.Select(question => question.Content.Text));
        Assert.Equal(quiz.Questions.SelectMany(question => question.Content.Options), storedQuiz.Questions.SelectMany(question => question.Content.Options));
    }

    /// <summary>
    /// Проверяет конфликт двух правок разных вопросов одного агрегата
    /// </summary>
    [Fact]
    public async Task RejectsConcurrentEditsToDifferentQuestions()
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source);
        await SaveTopicAndQuizAsync(topic, quiz);

        await using var firstScope = fixture.Services.CreateAsyncScope();
        await using var secondScope = fixture.Services.CreateAsyncScope();
        var first = await LoadQuizAsync(firstScope.ServiceProvider, quiz.Id);
        var second = await LoadQuizAsync(secondScope.ServiceProvider, quiz.Id);
        var firstQuestion = first.Questions.First();
        var secondQuestion = second.Questions.Last();

        first.EditQuestion(firstQuestion.Id, source, firstQuestion.Content with { Text = "Первая правка" });
        second.EditQuestion(secondQuestion.Id, source, secondQuestion.Content with { Text = "Конкурентная правка" });
        Assert.True(await firstScope.ServiceProvider.GetRequiredService<IQuizRepository>().SaveEditorChangesAsync(default));
        Assert.False(await secondScope.ServiceProvider.GetRequiredService<IQuizRepository>().SaveEditorChangesAsync(default));

        await using var verifyScope = fixture.Services.CreateAsyncScope();
        var stored = await LoadQuizAsync(verifyScope.ServiceProvider, quiz.Id);
        Assert.Equal(quiz.Version + 1, stored.Version);
        Assert.Equal("Первая правка", stored.FindQuestion(firstQuestion.Id).Content.Text);
        Assert.Equal("Вопрос 6", stored.FindQuestion(secondQuestion.Id).Content.Text);
    }

    /// <summary>
    /// Проверяет частичный индекс и атомарное завершение задания с квизами
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AllowsOnlyOneActiveJobPerTopic(bool isRunning)
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var job = new GenerationJob(topic.Id);
        if (isRunning)
            job.Start();

        await using (var setup = fixture.Services.CreateAsyncScope())
        {
            setup.ServiceProvider.GetRequiredService<ITopicRepository>().Add(topic);
            setup.ServiceProvider.GetRequiredService<IGenerationJobRepository>().Add(job);
            await setup.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(default);
        }

        await using (var duplicate = fixture.Services.CreateAsyncScope())
        {
            duplicate.ServiceProvider.GetRequiredService<IGenerationJobRepository>().Add(new GenerationJob(topic.Id));
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => duplicate.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(default));
            Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        }

        var failed = new GenerationJob(topic.Id);
        failed.Start();
        failed.Fail("Временная ошибка");
        await using (var saveFailure = fixture.Services.CreateAsyncScope())
        {
            var services = saveFailure.ServiceProvider;
            services.GetRequiredService<IGenerationJobRepository>().Add(failed);
            await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(default);
        }

        await using (var retry = fixture.Services.CreateAsyncScope())
        {
            var services = retry.ServiceProvider;
            var storedFailure = Assert.IsType<GenerationJob>(await services.GetRequiredService<IGenerationJobRepository>().GetAsync(failed.Id, default));
            Assert.Equal(GenerationState.Failed, storedFailure.State);
            Assert.Equal("Временная ошибка", storedFailure.Error);
            storedFailure.Retry();
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(default));
            Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        }

        await using (var complete = fixture.Services.CreateAsyncScope())
        {
            var services = complete.ServiceProvider;
            var stored = await services.GetRequiredService<IGenerationJobRepository>().GetActiveAsync(topic.Id, default);
            Assert.NotNull(stored);
            Assert.Equal(job.Id, stored.Id);
            if (!isRunning)
                stored.Start();
            stored.SourcesFetched(source);
            foreach (var _ in Enum.GetValues<QuizKind>())
                stored.RecordQuiz();
            stored.Generated();
            stored.Validated();
            var quizzes = Enum.GetValues<QuizKind>().Select(kind => DomainFixture.CreateQuiz(source, kind, stored.Id)).ToArray();
            stored.Complete(source, quizzes);
            var repository = services.GetRequiredService<IQuizRepository>();
            foreach (var quiz in quizzes)
                repository.Add(quiz);
            await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(default);
        }

        await using var next = fixture.Services.CreateAsyncScope();
        var jobs = next.ServiceProvider.GetRequiredService<IGenerationJobRepository>();
        Assert.Null(await jobs.GetActiveAsync(topic.Id, default));
        Assert.Equal(5, (await next.ServiceProvider.GetRequiredService<IQuizRepository>().GetByTopicAsync(topic.Id, default)).Count);
        jobs.Add(new GenerationJob(topic.Id));
        await next.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(default);
    }

    /// <summary>
    /// Проверяет JSON-снимок, раскрытия и журнал во вновь открытых областях
    /// </summary>
    [Fact]
    public async Task PersistsAttemptAndResetOfAdaptationLog()
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source, QuizKind.PictureGuess);
        quiz.MarkReady();
        var attempt = new Attempt(Guid.NewGuid(), quiz, source);
        var finishedAttempt = new Attempt(attempt.PlayerId, quiz, source);
        for (var index = 0; index < Attempt.QuestionLimit; index++)
            finishedAttempt.Answer(finishedAttempt.ServeNext().QuestionId, 0);
        var adaptation = new PlayerAdaptation(attempt.PlayerId);
        adaptation.ApplyAttempt(finishedAttempt, quiz.Kind, topic.Title, DomainFixture.Now);

        await using (var setup = fixture.Services.CreateAsyncScope())
        {
            var services = setup.ServiceProvider;
            services.GetRequiredService<ITopicRepository>().Add(topic);
            services.GetRequiredService<IQuizRepository>().Add(quiz);
            services.GetRequiredService<IAttemptRepository>().Add(attempt);
            services.GetRequiredService<IAttemptRepository>().Add(finishedAttempt);
            services.GetRequiredService<IPlayerAdaptationRepository>().Add(adaptation);
            await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(default);
        }

        await using (var edit = fixture.Services.CreateAsyncScope())
        {
            var services = edit.ServiceProvider;
            var storedAttempt = await services.GetRequiredService<IAttemptRepository>().GetAsync(attempt.Id, default);
            Assert.NotNull(storedAttempt);
            var served = storedAttempt.ServeNext();
            storedAttempt.RevealImage(served.QuestionId);
            storedAttempt.RevealImage(served.QuestionId);

            var storedAdaptation = await services.GetRequiredService<IPlayerAdaptationRepository>().GetAsync(adaptation.Id, default);
            Assert.NotNull(storedAdaptation);
            var entry = Assert.Single(storedAdaptation.Events);
            Assert.Equal(finishedAttempt.Id, entry.AttemptId);
            Assert.Equal(3, storedAdaptation.StartingDifficulty);
            storedAdaptation.Reset();
            await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(default);
        }

        await using var verify = fixture.Services.CreateAsyncScope();
        var repository = verify.ServiceProvider.GetRequiredService<IAttemptRepository>();
        var loaded = await repository.GetAsync(attempt.Id, default);
        Assert.NotNull(loaded);
        Assert.Equal(attempt.Version + 3, loaded.Version);
        Assert.Equal(source.Images[0], loaded.Pool[0].Image);
        var question = Assert.Single(loaded.Served);
        Assert.Equal(2, question.TargetDifficulty);
        Assert.Equal(2, question.ServedDifficulty);
        Assert.Equal(2, question.RevealCount);
        Assert.Equal(50, loaded.Answer(question.QuestionId, 0));

        var reset = await verify.ServiceProvider.GetRequiredService<IPlayerAdaptationRepository>().GetAsync(adaptation.Id, default);
        Assert.NotNull(reset);
        Assert.Equal(adaptation.Version + 1, reset.Version);
        Assert.Empty(reset.Events);
        Assert.Equal(2, reset.StartingDifficulty);
    }

    /// <summary>
    /// Сохраняет тему и викторину в одной области
    /// </summary>
    private async Task SaveTopicAndQuizAsync(Topic topic, Quiz quiz)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<ITopicRepository>().Add(topic);
        services.GetRequiredService<IQuizRepository>().Add(quiz);
        await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(default);
    }

    /// <summary>
    /// Загружает существующую викторину
    /// </summary>
    private static async Task<Quiz> LoadQuizAsync(IServiceProvider services, Guid id)
    {
        var quiz = await services.GetRequiredService<IQuizRepository>().GetAsync(id, default);
        return Assert.IsType<Quiz>(quiz);
    }
}
