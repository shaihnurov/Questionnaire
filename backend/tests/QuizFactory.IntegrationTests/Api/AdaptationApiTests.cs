using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using QuizFactory.Application.Features.Adaptation;
using QuizFactory.Application.Features.Play;
using QuizFactory.Domain.Entities;
using QuizFactory.IntegrationTests.Persistence.Context;
using QuizFactory.Persistence.Context;
using QuizFactory.Tests.Domain;

namespace QuizFactory.IntegrationTests.Api;

/// <summary>
/// Проверяет API адаптации и конкурентные записи PostgreSQL
/// </summary>
public sealed class AdaptationApiTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    /// <summary>
    /// Проверяет обязательный непустой идентификатор игрока
    /// </summary>
    [Theory]
    [InlineData("GET")]
    [InlineData("DELETE")]
    public async Task ValidatesPlayerIdHeader(string method)
    {
        await using var app = fixture.CreateFactory();
        using var client = app.CreateClient();
        foreach (var header in new[] { null, "bad-id", Guid.Empty.ToString() })
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), "/adaptation");
            if (header is not null)
                request.Headers.Add("X-Player-Id", header);
            using var response = await client.SendAsync(request);
            await AssertProblemAsync(response, HttpStatusCode.BadRequest, "invalid_player_id");
        }
    }

    /// <summary>
    /// Проверяет результат, последующую выдачу и сброс отдельно по игрокам
    /// </summary>
    [Fact]
    public async Task ResetClearsResultAdaptationWithoutReprocessingCompletedAttempt()
    {
        var (topic, quiz) = await SeedQuizAsync();
        await using var app = fixture.CreateFactory();
        using var player = app.CreateClient();
        using var other = app.CreateClient();
        SetPlayer(player, Guid.NewGuid());
        SetPlayer(other, Guid.NewGuid());

        var initial = await ReadAdaptationAsync(player);
        Assert.Equal(2, initial.StartingDifficulty);
        Assert.Equal(new AdaptationRulesDto(2, 1, 3, 75, 40), initial.Rules);
        Assert.Empty(initial.Events);
        var last = await PrepareFinalAnswerAsync(player, quiz.Id);
        using var answer = await AnswerAsync(player, last, 1);
        Assert.True((await ReadAsync<AnswerResponseDto>(answer)).State.IsCompleted);

        var adaptation = await ReadAdaptationAsync(player);
        var entry = Assert.Single(adaptation.Events);
        Assert.Equal(3, adaptation.StartingDifficulty);
        Assert.Equal(last.AttemptId, entry.AttemptId);
        Assert.Equal("HighScore", entry.Signal);
        Assert.Equal("QuickFacts", entry.QuizKind);
        Assert.Equal(topic.Title, entry.TopicTitle);
        Assert.Equal(75, entry.ScorePercent);
        Assert.Equal(3, (await StartAsync(player, quiz.Id)).CurrentQuestion?.TargetDifficulty);
        Assert.Equal(2, (await StartAsync(other, quiz.Id)).CurrentQuestion?.TargetDifficulty);
        Assert.Empty((await ReadAdaptationAsync(other)).Events);

        var otherLast = await PrepareFinalAnswerAsync(other, quiz.Id);
        using var otherAnswer = await AnswerAsync(other, otherLast, 1);
        otherAnswer.EnsureSuccessStatusCode();

        var resultPath = $"/attempts/{last.AttemptId}/result";
        var before = Assert.IsType<AttemptResultDto>(await player.GetFromJsonAsync<AttemptResultDto>(resultPath));
        Assert.Equal(new AttemptAdaptationDto(2, 3, entry.Reason), before.Adaptation);

        using var reset = await player.DeleteAsync("/adaptation");
        var resetState = await ReadAsync<AdaptationDto>(reset);
        Assert.Equal(initial.StartingDifficulty, resetState.StartingDifficulty);
        Assert.Equal(initial.Rules, resetState.Rules);
        Assert.Empty(resetState.Events);
        Assert.Equal(2, (await StartAsync(player, quiz.Id)).CurrentQuestion?.TargetDifficulty);
        Assert.Single((await ReadAdaptationAsync(other)).Events);

        var after = Assert.IsType<AttemptResultDto>(await player.GetFromJsonAsync<AttemptResultDto>(resultPath));
        Assert.Null(after.Adaptation);
        Assert.Equal(before.Score, after.Score);
        Assert.Equal(before.Questions.ToArray(), after.Questions.ToArray());
        using var duplicate = await AnswerAsync(player, last, 1);
        await AssertProblemAsync(duplicate, HttpStatusCode.Conflict, "question_not_current");
        Assert.Empty((await ReadAdaptationAsync(player)).Events);
        using var repeatedReset = await player.DeleteAsync("/adaptation");
        Assert.Empty((await ReadAsync<AdaptationDto>(repeatedReset)).Events);
    }

    /// <summary>
    /// Проверяет лимит API и доступ к более старому событию из результата
    /// </summary>
    [Fact]
    public async Task ListsLatestFiftyWithoutTruncatingStoredHistory()
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source);
        quiz.MarkReady();
        var playerId = Guid.NewGuid();
        var adaptation = new PlayerAdaptation(playerId);
        var attempts = Enumerable.Range(0, 51).Select(index =>
        {
            var attempt = new Attempt(playerId, quiz, source);
            for (var answer = 0; answer < Attempt.QuestionLimit; answer++)
                attempt.Answer(attempt.ServeNext().QuestionId, answer < 2 ? 0 : 1);
            adaptation.ApplyAttempt(attempt, quiz.Kind, topic.Title, DomainFixture.Now.AddSeconds(index));
            return attempt;
        }).ToArray();

        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
        db.AddRange(topic, quiz, adaptation);
        db.AddRange(attempts);
        await db.SaveChangesAsync();

        await using var app = fixture.CreateFactory();
        using var client = app.CreateClient();
        SetPlayer(client, playerId);
        var summary = await ReadAdaptationAsync(client);
        Assert.Equal(attempts.Skip(1).Reverse().Select(item => item.Id), summary.Events.Select(item => item.AttemptId));
        var oldest = await client.GetFromJsonAsync<AttemptResultDto>($"/attempts/{attempts[0].Id}/result");
        Assert.NotNull(oldest?.Adaptation);
    }

    /// <summary>
    /// Проверяет конкуренцию создания и обновления состояния одного игрока
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConcurrentCompletionsApplyBothSignalsWithoutLosingAnEvent(bool hasAdaptation)
    {
        var playerId = Guid.NewGuid();
        var (_, quiz) = await SeedQuizAsync(hasAdaptation ? playerId : null);
        var bothReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var writes = 0;
        var interceptor = new BeforeCompletionSave(async token =>
        {
            if (Interlocked.Increment(ref writes) == 2)
                bothReady.SetResult();
            await bothReady.Task.WaitAsync(TimeSpan.FromSeconds(15), token);
        });
        await using var app = fixture.CreateFactory().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddDbContext<QuizFactoryDbContext>(options => options.AddInterceptors(interceptor))));
        using var client = app.CreateClient();
        SetPlayer(client, playerId);
        var high = await PrepareFinalAnswerAsync(client, quiz.Id, 0);
        var low = await PrepareFinalAnswerAsync(client, quiz.Id, 1);

        var highRequest = AnswerAsync(client, high, 0);
        var lowRequest = AnswerAsync(client, low, 1);
        using var highResponse = await highRequest;
        using var lowResponse = await lowRequest;
        Assert.True((await ReadAsync<AnswerResponseDto>(highResponse)).State.IsCompleted);
        Assert.True((await ReadAsync<AnswerResponseDto>(lowResponse)).State.IsCompleted);

        var summary = await ReadAdaptationAsync(client);
        Assert.Equal(3, writes);
        Assert.Equal(2, summary.StartingDifficulty);
        Assert.Equal(2, summary.Events.Count);
        Assert.Contains(summary.Events, entry => entry.AttemptId == high.AttemptId && entry.Signal == "HighScore");
        Assert.Contains(summary.Events, entry => entry.AttemptId == low.AttemptId && entry.Signal == "LowScore");
        var first = Assert.Single(summary.Events, entry => entry.OldValue == 2);
        var second = Assert.Single(summary.Events, entry => entry.NewValue == 2);
        Assert.Equal(first.NewValue, second.OldValue);
    }

    /// <summary>
    /// Проверяет исчерпание повтора и откат последнего ответа
    /// </summary>
    [Fact]
    public async Task SecondAdaptationConflictLeavesFinalAnswerUncommitted()
    {
        var playerId = Guid.NewGuid();
        var (_, quiz) = await SeedQuizAsync(playerId);
        var writes = 0;
        var interceptor = new BeforeCompletionSave(async token =>
        {
            Interlocked.Increment(ref writes);
            await using var scope = fixture.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""UPDATE "PlayerAdaptations" SET "Version" = "Version" + 1 WHERE "Id" = {playerId}""", token);
        });
        await using var app = fixture.CreateFactory().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddDbContext<QuizFactoryDbContext>(options => options.AddInterceptors(interceptor))));
        using var client = app.CreateClient();
        SetPlayer(client, playerId);
        var last = await PrepareFinalAnswerAsync(client, quiz.Id);

        using var response = await AnswerAsync(client, last, 0);
        await AssertProblemAsync(response, HttpStatusCode.Conflict, "adaptation_version_conflict");

        Assert.Equal(2, writes);
        var statePath = $"/attempts/{last.AttemptId}";
        var state = Assert.IsType<AttemptStateDto>(await client.GetFromJsonAsync<AttemptStateDto>(statePath));
        Assert.False(state.IsCompleted);
        Assert.Equal(last.Score, state.Score);
        Assert.Equal(last.CurrentQuestion?.QuestionId, state.CurrentQuestion?.QuestionId);
        Assert.Equal(3, state.AnsweredCount);
        using var result = await client.GetAsync(statePath + "/result");
        await AssertProblemAsync(result, HttpStatusCode.Conflict, "result_not_ready");
        var summary = await ReadAdaptationAsync(client);
        Assert.Equal(2, summary.StartingDifficulty);
        Assert.Empty(summary.Events);
    }

    /// <summary>
    /// Проверяет очистку исторического состояния при обновлении схемы
    /// </summary>
    [Fact]
    public async Task MigrationClearsLegacyAdaptationAndPreservesAttempts()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var fixtureDb = scope.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
        var schema = $"upgrade_{Guid.NewGuid():N}";
        var createSchema = "CREATE SCHEMA " + schema;
        await fixtureDb.Database.ExecuteSqlRawAsync(createSchema);
        var connection = new NpgsqlConnectionStringBuilder(fixtureDb.Database.GetConnectionString()) { SearchPath = schema };
        var options = new DbContextOptionsBuilder<QuizFactoryDbContext>().UseNpgsql(connection.ConnectionString).Options;
        await using var db = new QuizFactoryDbContext(options);
        await db.Database.MigrateAsync();
        var (topic, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source);
        quiz.MarkReady();
        var playerId = Guid.NewGuid();
        var attempt = new Attempt(playerId, quiz, source);
        for (var index = 0; index < Attempt.QuestionLimit; index++)
            attempt.Answer(attempt.ServeNext().QuestionId, 0);
        db.AddRange(topic, quiz, attempt);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await db.GetService<IMigrator>().MigrateAsync("20261212154244_PersistQuizGenerationFailures");
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "PlayerAdaptations" ("Id", "Version", "StartingDifficulty") VALUES ({playerId}, 5, 3);
            INSERT INTO "PlayerAdaptationEvents" ("StateId", "Id", "AttemptId", "Signal", "OldValue", "NewValue", "Reason", "OccurredAt")
            VALUES ({playerId}, {Guid.NewGuid()}, {attempt.Id}, 0, 2, 3, 'Legacy reason', {DomainFixture.Now});
            """);

        await db.Database.MigrateAsync();

        var state = await db.Set<PlayerAdaptation>().AsNoTracking().SingleAsync(item => item.Id == playerId);
        Assert.Equal(2, state.StartingDifficulty);
        Assert.Equal(6, state.Version);
        Assert.Empty(state.Events);
        var storedAttempt = await db.Set<Attempt>().AsNoTracking().SingleAsync(item => item.Id == attempt.Id);
        Assert.True(storedAttempt.IsCompleted);
        Assert.Equal(400, storedAttempt.Score);
        Assert.False(await db.Set<Attempt>().Where(item => item.Id == attempt.Id)
            .Select(item => EF.Property<bool>(item, "AdaptationProcessed")).SingleAsync());
    }

    /// <summary>
    /// Подготавливает готовый квиз и при необходимости состояние игрока
    /// </summary>
    private async Task<(Topic Topic, Quiz Quiz)> SeedQuizAsync(Guid? playerId = null)
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source);
        quiz.MarkReady();
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
        db.AddRange(topic, quiz);
        if (playerId is Guid id)
            db.Add(new PlayerAdaptation(id));
        await db.SaveChangesAsync();
        return (topic, quiz);
    }

    /// <summary>
    /// Привязывает клиент к идентификатору игрока
    /// </summary>
    private static void SetPlayer(HttpClient client, Guid playerId) => client.DefaultRequestHeaders.Add("X-Player-Id", playerId.ToString());

    /// <summary>
    /// Запускает квиз и возвращает первую выдачу
    /// </summary>
    private static async Task<AttemptStateDto> StartAsync(HttpClient client, Guid quizId)
    {
        using var response = await client.PostAsync($"/play/quizzes/{quizId}/attempts", null);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return Assert.IsType<AttemptStateDto>(await response.Content.ReadFromJsonAsync<AttemptStateDto>());
    }

    /// <summary>
    /// Отвечает на три вопроса и возвращает состояние перед завершением
    /// </summary>
    private static async Task<AttemptStateDto> PrepareFinalAnswerAsync(HttpClient client, Guid quizId, int optionIndex = 0)
    {
        var state = await StartAsync(client, quizId);
        for (var index = 0; index < Attempt.QuestionLimit - 1; index++)
        {
            using var response = await AnswerAsync(client, state, optionIndex);
            state = (await ReadAsync<AnswerResponseDto>(response)).State;
        }
        return state;
    }

    /// <summary>
    /// Отправляет вариант для текущего вопроса
    /// </summary>
    private static Task<HttpResponseMessage> AnswerAsync(HttpClient client, AttemptStateDto attempt, int optionIndex)
    {
        var question = Assert.IsType<PlayQuestionDto>(attempt.CurrentQuestion);
        return client.PostAsJsonAsync($"/attempts/{attempt.AttemptId}/answer", new { questionId = question.QuestionId, optionIndex });
    }

    /// <summary>
    /// Читает сводку адаптации игрока
    /// </summary>
    private static async Task<AdaptationDto> ReadAdaptationAsync(HttpClient client) =>
        Assert.IsType<AdaptationDto>(await client.GetFromJsonAsync<AdaptationDto>("/adaptation"));

    /// <summary>
    /// Читает успешный ответ API
    /// </summary>
    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return Assert.IsType<T>(await response.Content.ReadFromJsonAsync<T>());
    }

    /// <summary>
    /// Проверяет статус и стабильный код ошибки
    /// </summary>
    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(code, problem.GetProperty("code").GetString());
    }

    /// <summary>
    /// Синхронизирует записи только перед сохранением последнего ответа
    /// </summary>
    private sealed class BeforeCompletionSave(Func<CancellationToken, Task> beforeSave) : SaveChangesInterceptor
    {
        /// <inheritdoc/>
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<Attempt>().Any(entry => entry.State == EntityState.Modified && entry.Entity.IsCompleted))
                await beforeSave(cancellationToken);
            return result;
        }
    }
}
