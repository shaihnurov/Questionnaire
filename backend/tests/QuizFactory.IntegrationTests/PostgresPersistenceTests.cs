using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using QuizFactory.Application;
using QuizFactory.Domain;
using QuizFactory.Persistence;
using QuizFactory.Tests;
using Testcontainers.PostgreSql;

namespace QuizFactory.IntegrationTests;

/// <summary>
/// Запускает чистый PostgreSQL и API с начальной миграцией
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    /// <summary>
    /// Изолированный контейнер базы для набора тестов
    /// </summary>
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    /// <summary>
    /// Хост, который применяет миграцию при инициализации
    /// </summary>
    private WebApplicationFactory<Program> _app = null!;

    /// <summary>
    /// Сервисы приложения, прошедшего стартовые миграции
    /// </summary>
    public IServiceProvider Services => _app.Services;

    /// <summary>
    /// Запускает контейнер и хост приложения
    /// </summary>
    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _app = CreateFactory();
        using var client = _app.CreateClient();
        using var response = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>
    /// Создаёт новый хост на той же базе
    /// </summary>
    public WebApplicationFactory<Program> CreateFactory() => new WebApplicationFactory<Program>()
        .WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Postgres"] = _postgres.GetConnectionString() })));

    /// <summary>
    /// Освобождает хост и контейнер даже после ошибки старта
    /// </summary>
    public async Task DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}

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
        Assert.Single(await db.Database.GetAppliedMigrationsAsync());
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
        await firstScope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(default);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => secondScope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(default));

        await using var verifyScope = fixture.Services.CreateAsyncScope();
        var stored = await LoadQuizAsync(verifyScope.ServiceProvider, quiz.Id);
        Assert.Equal(quiz.Version + 1, stored.Version);
        Assert.Equal("Первая правка", stored.FindQuestion(firstQuestion.Id).Content.Text);
        Assert.Equal("Вопрос 6", stored.FindQuestion(secondQuestion.Id).Content.Text);
    }

    /// <summary>
    /// Проверяет частичный индекс и атомарное завершение задания с квизами
    /// </summary>
    [Fact]
    public async Task AllowsOnlyOneUnfinishedJobPerTopic()
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var job = new GenerationJob(topic.Id);
        job.Fail("Временная ошибка");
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

        await using (var complete = fixture.Services.CreateAsyncScope())
        {
            var services = complete.ServiceProvider;
            var stored = await services.GetRequiredService<IGenerationJobRepository>().GetUnfinishedAsync(topic.Id, default);
            Assert.NotNull(stored);
            Assert.Equal(job.Id, stored.Id);
            Assert.Equal("Временная ошибка", stored.Error);
            stored.Retry();
            stored.SourcesFetched(source);
            stored.Generated("черновые данные");
            stored.Validated("проверенные данные");
            var quizzes = Enum.GetValues<QuizKind>().Select(kind => DomainFixture.CreateQuiz(source, kind)).ToArray();
            stored.Complete(quizzes);
            var repository = services.GetRequiredService<IQuizRepository>();
            foreach (var quiz in quizzes)
                repository.Add(quiz);
            await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(default);
        }

        await using var next = fixture.Services.CreateAsyncScope();
        var jobs = next.ServiceProvider.GetRequiredService<IGenerationJobRepository>();
        Assert.Null(await jobs.GetUnfinishedAsync(topic.Id, default));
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
        var adaptation = new MechanicAdaptation();
        adaptation.ApplyQuizReady(quiz, DomainFixture.Now);

        await using (var setup = fixture.Services.CreateAsyncScope())
        {
            var services = setup.ServiceProvider;
            services.GetRequiredService<ITopicRepository>().Add(topic);
            services.GetRequiredService<IQuizRepository>().Add(quiz);
            services.GetRequiredService<IAttemptRepository>().Add(attempt);
            services.GetRequiredService<IMechanicAdaptationRepository>().Add(adaptation);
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

            var storedAdaptation = await services.GetRequiredService<IMechanicAdaptationRepository>().GetAsync(adaptation.Id, default);
            Assert.NotNull(storedAdaptation);
            var entry = Assert.Single(storedAdaptation.Events);
            Assert.Equal(quiz.Id, entry.SourceId);
            Assert.Equal(AdaptationSourceType.Quiz, entry.SourceType);
            Assert.Equal(1.1m, storedAdaptation.ImageRevealWeight);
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

        var reset = await verify.ServiceProvider.GetRequiredService<IMechanicAdaptationRepository>().GetAsync(adaptation.Id, default);
        Assert.NotNull(reset);
        Assert.Equal(adaptation.Version + 1, reset.Version);
        Assert.Empty(reset.Events);
        Assert.Equal(1m, reset.ImageRevealWeight);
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
