using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Features.Topics;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Persistence.Context;
using QuizFactory.Persistence.Demo;
using QuizFactory.Tests.Domain;
using Testcontainers.PostgreSql;

namespace QuizFactory.IntegrationTests.Persistence.Demo;

/// <summary>
/// Проверяет экспорт и загрузку демофайла в изолированных базах PostgreSQL
/// </summary>
public sealed class DemoSeedTests : IAsyncLifetime
{
    /// <summary>
    /// Контейнер с отдельными исходной и целевой базами
    /// </summary>
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    /// <summary>
    /// Временный каталог демофайла
    /// </summary>
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("quiz-demo-tests-");

    /// <summary>
    /// Путь к файлу экспорта в текущем тесте
    /// </summary>
    private string SeedPath => Path.Combine(_directory.FullName, "demo-topic.json");

    /// <summary>
    /// Запускает PostgreSQL для текущего теста
    /// </summary>
    public Task InitializeAsync() => _postgres.StartAsync();

    /// <summary>
    /// Удаляет временный демофайл и освобождает контейнер
    /// </summary>
    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
        File.Delete(SeedPath);
        _directory.Delete();
    }

    /// <summary>
    /// Проверяет явное включение импорта и обновление рейтинга существующей демотемы
    /// </summary>
    [Fact]
    public async Task StartupSeedingIsOptInAndRefreshPreservesDemoQuizzes()
    {
        await using var empty = new TestApiFactory().WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Postgres"] = _postgres.GetConnectionString() })));
        using var emptyClient = empty.CreateClient();
        Assert.Empty((await emptyClient.GetFromJsonAsync<TopicSummaryDto[]>("/topics"))!);

        await using var seeded = empty.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["DemoSeed:Enabled"] = "true" })));
        using var seededClient = seeded.CreateClient();
        var originalTopic = Assert.Single((await seededClient.GetFromJsonAsync<TopicSummaryDto[]>("/topics"))!);
        Assert.True(originalTopic.IsDemo);
        var path = $"/topics/{originalTopic.Id}";
        var original = Assert.IsType<TopicDetailsDto>(await seededClient.GetFromJsonAsync<TopicDetailsDto>(path));
        Assert.Equal(5, original.Quizzes.Count);

        await using var scope = seeded.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
        var topic = await db.Set<Topic>().SingleAsync();
        var pageId = Assert.IsType<long>(topic.WikipediaPageId);
        var rankingDay = Assert.IsType<DateOnly>(topic.RankingDay).AddDays(1);
        var ranking = new TopicRanking(rankingDay, [new RankedTopic(pageId, topic.Title, topic.SourceUrl!, topic.Summary, 1, 123, [])]);

        await using var refreshing = seeded.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<ITopicSource>(new RecordedDemoRanking(ranking))));
        using var client = refreshing.CreateClient();
        using var refresh = await client.PostAsync("/topics/refresh", null);
        refresh.EnsureSuccessStatusCode();
        var refreshedTopic = Assert.Single((await refresh.Content.ReadFromJsonAsync<TopicSummaryDto[]>())!);
        Assert.Equal(originalTopic.Id, refreshedTopic.Id);
        Assert.True(refreshedTopic.IsDemo);
        Assert.Equal(123, refreshedTopic.Views);

        var refreshed = Assert.IsType<TopicDetailsDto>(await client.GetFromJsonAsync<TopicDetailsDto>(path));
        Assert.Equal(original.Snapshot?.Id, refreshed.Snapshot?.Id);
        Assert.Equal(original.Quizzes.AsEnumerable(), refreshed.Quizzes);
    }

    /// <summary>
    /// Возвращает записанное обновление рейтинга без сети
    /// </summary>
    private sealed class RecordedDemoRanking(TopicRanking ranking) : ITopicSource
    {
        /// <inheritdoc/>
        public Task<TopicRanking> GetRankingAsync(CancellationToken cancellationToken) => Task.FromResult(ranking);

        /// <inheritdoc/>
        public Task<TopicMaterials> GetMaterialsAsync(long pageId, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The existing demo snapshot should be reused.");
    }

    /// <summary>
    /// Загружает все материалы и пять викторин в пустую базу
    /// </summary>
    [Fact]
    public async Task ImportsIntoEmptyDatabase()
    {
        var (original, snapshot, _) = await ExportTestDataAsync();
        await using var target = await CreateEmptyTargetAsync();
        Assert.Empty(await target.Set<Topic>().ToListAsync());
        Assert.Empty(await target.Set<Quiz>().ToListAsync());

        await new DemoSeedStore(target).ImportAsync(SeedPath, default);
        target.ChangeTracker.Clear();

        var topic = await target.Set<Topic>().Include(item => item.Snapshots).SingleAsync();
        Assert.True(topic.IsDemo);
        Assert.Equal(original.Id, topic.Id);
        Assert.Equal(original.WikipediaPageId, topic.WikipediaPageId);
        Assert.Equal(snapshot.Id, Assert.Single(topic.Snapshots).Id);
        Assert.Equal(Enum.GetValues<QuizKind>(), await target.Set<Quiz>().OrderBy(quiz => quiz.Kind).Select(quiz => quiz.Kind).ToArrayAsync());
    }

    /// <summary>
    /// При втором запуске сохраняет правки редактора и число записей
    /// </summary>
    [Fact]
    public async Task SecondImportLeavesEditorChangesIntact()
    {
        var (_, _, originalQuizzes) = await ExportTestDataAsync();
        await using var target = await CreateEmptyTargetAsync();
        var store = new DemoSeedStore(target);
        await store.ImportAsync(SeedPath, default);
        var quizId = originalQuizzes[0].Id;
        var quiz = await target.Set<Quiz>().SingleAsync(item => item.Id == quizId);
        var questionId = quiz.Questions.Last().Id;
        quiz.SetQuestionEnabled(questionId, false);
        await target.SaveChangesAsync();
        var version = quiz.Version;
        target.ChangeTracker.Clear();

        await store.ImportAsync(SeedPath, default);

        var stored = await target.Set<Quiz>().AsNoTracking().SingleAsync(item => item.Id == quizId);
        Assert.Equal(version, stored.Version);
        Assert.Equal(QuizStatus.Editing, stored.Status);
        Assert.False(stored.FindQuestion(questionId).IsEnabled);
        Assert.Equal(1, await target.Set<Topic>().CountAsync());
        Assert.Equal(1, await target.Set<SourceSnapshot>().CountAsync());
        Assert.Equal(5, await target.Set<Quiz>().CountAsync());
    }

    /// <summary>
    /// Сверяет исходные материалы и редакторские данные после экспорта и импорта
    /// </summary>
    [Fact]
    public async Task ExportThenImportPreservesReviewedContent()
    {
        var (topic, snapshot, quizzes) = await ExportTestDataAsync();
        using var json = JsonDocument.Parse(await File.ReadAllTextAsync(SeedPath));
        Assert.Contains("CC BY-SA 4.0", json.RootElement.GetProperty("attribution").GetString());
        await using var target = await CreateEmptyTargetAsync();
        await new DemoSeedStore(target).ImportAsync(SeedPath, default);
        target.ChangeTracker.Clear();

        var importedTopic = await target.Set<Topic>().Include(item => item.Snapshots).SingleAsync();
        Assert.Equal(topic.Title, importedTopic.Title);
        Assert.Equal(topic.SourceUrl, importedTopic.SourceUrl);
        Assert.Equal(topic.Summary, importedTopic.Summary);
        var importedSnapshot = Assert.Single(importedTopic.Snapshots);
        Assert.Equal(snapshot.Id, importedSnapshot.Id);
        Assert.Equal(snapshot.RetrievedAt, importedSnapshot.RetrievedAt);
        Assert.Equal(snapshot.Fragments.AsEnumerable(), importedSnapshot.Fragments.AsEnumerable());
        Assert.Equal(snapshot.Images.AsEnumerable(), importedSnapshot.Images.AsEnumerable());

        var importedQuizzes = await target.Set<Quiz>().AsNoTracking().OrderBy(item => item.Kind).ToArrayAsync();
        Assert.Equal(quizzes.Select(quiz => (quiz.Id, quiz.Kind, quiz.Status, quiz.Version)),
            importedQuizzes.Select(quiz => (quiz.Id, quiz.Kind, quiz.Status, quiz.Version)));
        foreach (var (original, imported) in quizzes.Zip(importedQuizzes))
        {
            Assert.Equal(snapshot.Id, imported.SourceSnapshotId);
            Assert.Equal(original.Questions.Select(question => (question.Id, question.Position, question.IsEnabled)),
                imported.Questions.Select(question => (question.Id, question.Position, question.IsEnabled)));
            foreach (var (question, saved) in original.Questions.Zip(imported.Questions))
            {
                Assert.Equal(question.Content with { Options = saved.Content.Options }, saved.Content);
                Assert.Equal(question.Content.Options.AsEnumerable(), saved.Content.Options.AsEnumerable());
            }
        }
    }

    /// <summary>
    /// Сохраняет пробный набор с разными статусами и экспортирует его во временный файл
    /// </summary>
    private async Task<(Topic Topic, SourceSnapshot Snapshot, Quiz[] Quizzes)> ExportTestDataAsync()
    {
        var (_, template) = DomainFixture.CreateTopic();
        var topic = new Topic("The Game Awards 2026", 3);
        topic.PublishRanking(new DateOnly(2026, 12, 11), new RankedTopic(123, topic.Title, template.Url, "Test summary", 3, 500, []));
        var snapshot = topic.AddSnapshot(template.Url, template.RetrievedAt, template.Fragments, template.Images);
        var job = new GenerationJob(topic.Id);
        var quizzes = Enum.GetValues<QuizKind>().Select(kind => DomainFixture.CreateQuiz(snapshot, kind, job.Id)).ToArray();
        job.Start();
        job.Complete(snapshot, quizzes);
        quizzes[0].MarkReady();
        var edited = quizzes[1].Questions.First();
        quizzes[1].EditQuestion(edited.Id, snapshot, edited.Content with { Text = "Edited question", Options = [new("True", false), new("False", true)] });
        quizzes[1].SetQuestionEnabled(edited.Id, false);

        await using var source = CreateContext(_postgres.GetConnectionString());
        await source.Database.MigrateAsync();
        source.AddRange(topic, job);
        source.AddRange(quizzes);
        await source.SaveChangesAsync();
        await new DemoSeedStore(source).ExportAsync(SeedPath, default);
        return (topic, snapshot, quizzes);
    }

    /// <summary>
    /// Создаёт вторую базу в тестовом контейнере и применяет миграции
    /// </summary>
    private async Task<QuizFactoryDbContext> CreateEmptyTargetAsync()
    {
        await using var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("CREATE DATABASE demo_import", connection);
        await command.ExecuteNonQueryAsync();
        var options = new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString()) { Database = "demo_import" };
        var target = CreateContext(options.ConnectionString);
        await target.Database.MigrateAsync();
        return target;
    }

    /// <summary>
    /// Создаёт контекст для базы тестового контейнера
    /// </summary>
    private static QuizFactoryDbContext CreateContext(string connectionString) =>
        new(new DbContextOptionsBuilder<QuizFactoryDbContext>().UseNpgsql(connectionString).Options);
}
