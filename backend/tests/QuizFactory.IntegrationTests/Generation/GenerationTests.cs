using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Features.Generation;
using QuizFactory.Application.Features.Topics;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Domain.ValueObjects;
using QuizFactory.Infrastructure.Generation;
using QuizFactory.IntegrationTests.Persistence.Context;
using QuizFactory.Persistence.Context;
using QuizFactory.Tests.Domain;
using System.Collections.Concurrent;
using System.Data.Common;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace QuizFactory.IntegrationTests.Generation;

/// <summary>
/// Проверка очереди, источников, повторов и публикации полного набора
/// </summary>
public sealed class GenerationTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    /// <summary>
    /// Подхватывает задание после уведомления или резервной проверки с подключением тестового хоста
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ProcessesQueuedJobWithSignalOrFallback(bool notifyWorker)
    {
        var (topic, _) = StubGenerator.CreateTopic();
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
            db.Add(topic);
            await db.SaveChangesAsync();
        }

        var firstPoll = new FirstQueuePoll();
        await using var app = fixture.CreateFactory().WithWebHostBuilder(builder => builder.UseSetting("Generation:MinTextLength", "1")
            .UseSetting("Llm:BaseUrl", "http://localhost/v1").UseSetting("Llm:Model", "test")
            .ConfigureServices(services => services.AddSingleton<IQuestionGenerator>(new StubGenerator()).AddSingleton(new Random(17))
                .AddDbContext<QuizFactoryDbContext>(options => options.AddInterceptors(firstPoll))));
        using var client = app.CreateClient();
        var idleSince = await firstPoll.Completed.Task.WaitAsync(TimeSpan.FromSeconds(15));
        string path;
        if (notifyWorker)
        {
            using var response = await client.PostAsync($"/topics/{topic.Id}/generate", null);
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
            path = response.Headers.Location!.ToString();
        }
        else
        {
            await using var scope = fixture.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
            var queued = new GenerationJob(topic.Id);
            db.Add(queued);
            await db.SaveChangesAsync();
            path = $"/jobs/{queued.Id}";
        }

        var job = await WaitAsync(client, path);
        var elapsed = Stopwatch.GetElapsedTime(idleSince);
        if (notifyWorker)
            Assert.True(elapsed < TimeSpan.FromSeconds(8), $"Job processing after notification took {elapsed}.");
        else
            Assert.True(elapsed >= TimeSpan.FromSeconds(9), $"Fallback processed the job after only {elapsed}.");
        Assert.Equal("Completed", job.State);
        Assert.Equal(5, job.Quizzes.Length);
    }

    /// <summary>
    /// Проверяет восстановление, ошибку, повтор и сохранение порядка вариантов
    /// </summary>
    [Fact]
    public async Task RecoversAndRetriesWithProgress()
    {
        var (topic, source) = StubGenerator.CreateTopic();
        var stale = new GenerationJob(topic.Id);
        stale.Start();
        stale.SourcesFetched(source);
        stale.RecordQuiz();
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
            db.AddRange(topic, stale);
            await db.SaveChangesAsync();
        }
        var model = new StubGenerator { Defect = "deep_dive" };
        await using var app = fixture.CreateFactory().WithWebHostBuilder(builder => builder.UseSetting("Generation:MinTextLength", "1")
            .UseSetting("Llm:BaseUrl", "http://localhost/v1").UseSetting("Llm:Model", "test")
            .ConfigureServices(services => services.AddSingleton<IQuestionGenerator>(model).AddSingleton(new Random(17))));
        using var client = app.CreateClient();
        var path = $"/jobs/{stale.Id}";
        var failed = await WaitAsync(client, path);
        Assert.Equal("Failed", failed.State);
        Assert.True(failed.Stage == "Validating", failed.Error);
        Assert.Equal(5, failed.CompletedQuizzes);
        Assert.Equal(4, failed.Quizzes.Length);
        var failure = Assert.Single(failed.FailedQuizzes);
        Assert.Equal("DeepDive", failure.Kind);
        Assert.Equal(new QuizFailureReason("bad_slot", "Incorrect mechanic or difficulty.", 1), Assert.Single(failure.Reasons));
        var details = (await client.GetFromJsonAsync<TopicDetailsDto>($"/topics/{topic.Id}"))!;
        Assert.Equal(failed.Quizzes, details.LatestGenerationJob!.Quizzes);
        Assert.Equal(failure.Kind, Assert.Single(details.LatestGenerationJob.FailedQuizzes).Kind);
        Assert.Equal(failure.Reasons, Assert.Single(details.LatestGenerationJob.FailedQuizzes).Reasons);
        Assert.Equal(4, details.Quizzes.Count);
        var corrections = model.Requests.Skip(5).ToArray();
        Assert.Equal([1, 2], corrections.Select(request => request.RegenerationRound));
        Assert.All(corrections, request =>
        {
            Assert.StartsWith("QUIZ_KIND: DeepDive", request.UserPrompt);
            Assert.Equal([1], RequestedSlots(request));
        });
        await using (var update = app.Services.CreateAsyncScope())
        {
            var db = update.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
            var storedTopic = await db.Set<Topic>().SingleAsync(item => item.Id == topic.Id);
            var saved = await db.Set<Quiz>().Where(quiz => quiz.GenerationJobId == stale.Id).ToArrayAsync();
            Assert.Equal(4, saved.Length);
            saved.Single(quiz => quiz.Kind == QuizKind.QuickFacts).MarkReady();
            storedTopic.AddSnapshot(source.Url, source.RetrievedAt.AddMinutes(1), source.Fragments, []);
            await db.SaveChangesAsync();
        }
        model.Requests.Clear();
        model.Defect = null;
        var retry = await client.PostAsync(path + "/retry", null);
        Assert.Equal(HttpStatusCode.Accepted, retry.StatusCode);
        Assert.Equal(stale.Id, (await retry.Content.ReadFromJsonAsync<QueuedJobDto>())!.JobId);
        var completed = await WaitAsync(client, path);
        Assert.Equal("Completed", completed.State);
        Assert.Equal(5, completed.Quizzes.Length);
        Assert.Empty(completed.FailedQuizzes);
        Assert.All(failed.Quizzes, link => Assert.Contains(link, completed.Quizzes));
        Assert.StartsWith("QUIZ_KIND: DeepDive", Assert.Single(model.Requests).UserPrompt);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync(path + "/retry", null)).StatusCode);

        await using var read = app.Services.CreateAsyncScope();
        var context = read.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
        var quizzes = await context.Set<Quiz>().AsNoTracking().Where(q => q.GenerationJobId == stale.Id).ToArrayAsync();
        Assert.Equal(5, quizzes.Length);
        Assert.All(quizzes, quiz => Assert.Equal(source.Id, quiz.SourceSnapshotId));
        Assert.Equal(QuizStatus.ReadyForPublication, quizzes.Single(quiz => quiz.Kind == QuizKind.QuickFacts).Status);
        var questions = quizzes.SelectMany(q => q.Questions).Select(q => q.Content).ToArray();
        var indices = questions.Where(q => q.Mechanic != Mechanic.TrueFalse).Select(q =>
        {
            Assert.Equal("Alpha", Assert.Single(q.Options, option => option.IsCorrect).Text);
            return Array.FindIndex(q.Options.ToArray(), option => option.IsCorrect);
        }).Distinct().ToArray();
        Assert.True(indices.Length > 1);
        Assert.All(questions.Where(q => q.Mechanic == Mechanic.TrueFalse), q => Assert.Equal(["True", "False"], q.Options.Select(o => o.Text)));
        Assert.All(questions.Where(q => q.Mechanic == Mechanic.ImageReveal), q => Assert.Equal(source.Images.Single(i => i.Id == q.ImageId).Description, q.EvidenceQuote));

        var (otherTopic, _) = StubGenerator.CreateTopic();
        context.Add(otherTopic);
        await context.SaveChangesAsync();
        model.Defect = "length";
        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => client.PostAsync($"/topics/{otherTopic.Id}/generate", null)));
        var queued = Assert.Single(results, item => item.StatusCode == HttpStatusCode.Accepted);
        Assert.Single(results, item => item.StatusCode == HttpStatusCode.Conflict);
        var truncated = await WaitAsync(client, queued.Headers.Location!.ToString());
        Assert.Equal("Generating", truncated.Stage);
        Assert.Equal(0, truncated.CompletedQuizzes);
        Assert.Contains("Llm__MaxTokens", truncated.Error);
        Assert.Equal(2, model.Requests.Count);
    }

    /// <summary>
    /// Проверяет настраиваемый лимит, сокращение набора вопросов и остановку при успехе
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task ResendsOnlyUnresolvedQuestions(int limit)
    {
        var (topic, _) = StubGenerator.CreateTopic();
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
        db.Add(topic);
        await db.SaveChangesAsync();
        var model = new StubGenerator { Defect = "progressive" };
        var log = new ValidationLog();
        await using var app = fixture.CreateFactory().WithWebHostBuilder(builder => builder.UseSetting("Generation:MinTextLength", "1")
            .UseSetting("Generation:MaxRegenerationRounds", limit.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .UseSetting("Llm:BaseUrl", "http://localhost/v1").UseSetting("Llm:Model", "test")
            .ConfigureServices(services => services.AddSingleton<IQuestionGenerator>(model).AddSingleton<ILogger<GenerationWorker>>(log)));
        using var client = app.CreateClient();
        var response = await client.PostAsync($"/topics/{topic.Id}/generate", null);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var job = await WaitAsync(client, response.Headers.Location!.ToString());

        Assert.Equal(5, job.CompletedQuizzes);
        Assert.Equal(5 + (limit > 0 ? 2 : 0) + (limit > 1 ? 1 : 0), model.Requests.Count);
        var validationLogs = log.Messages.Where(entry => entry.Message.Contains("rejected slots", StringComparison.Ordinal)).ToArray();
        Assert.Equal(5 + Math.Min(limit, 2), validationLogs.Length);
        Assert.All(validationLogs, entry =>
        {
            Assert.Equal(LogLevel.Information, entry.Level);
            Assert.Matches(@"^Generation job [0-9a-f-]+, quiz \w+, round \d+: rejected slots \[(?:\d+=\w+(?:, \d+=\w+)*)?\]$", entry.Message);
        });
        Assert.EndsWith("quiz QuickFacts, round 0: rejected slots [1=quote_not_found, 2=bad_slot]", validationLogs[0].Message);
        if (limit > 0)
            Assert.EndsWith("quiz QuickFacts, round 1: rejected slots [2=duplicate_text]", validationLogs[5].Message);
        if (limit >= 2)
            Assert.EndsWith("quiz QuickFacts, round 2: rejected slots []", validationLogs[6].Message);
        var quickFactsTexts = Enumerable.Range(1, 6).Select(slot => $"QuickFacts question {slot}");
        if (limit > 0)
        {
            Assert.Equal([1], RequestedSlots(model.Requests[5]));
            Assert.Equal([2], RequestedSlots(model.Requests[6]));
            Assert.Equal(quickFactsTexts.Skip(2), AcceptedTexts(model.Requests[5]).Order());
            Assert.Equal(quickFactsTexts.Except(["QuickFacts question 2"]), AcceptedTexts(model.Requests[6]).Order());
            Assert.All(model.Requests.Skip(5).Take(2), request => Assert.Equal(1, request.RegenerationRound));
        }
        if (limit >= 2)
        {
            var correction = model.Requests[7];
            Assert.Equal([2], RequestedSlots(correction));
            Assert.Equal(2, correction.RegenerationRound);
            var accepted = AcceptedTexts(correction);
            Assert.Equal(quickFactsTexts.Except(["QuickFacts question 2"]), accepted.Order());
            var rejection = Assert.Single(PromptField(correction, "REJECTION_REASONS").EnumerateArray());
            Assert.Equal(2, rejection.GetProperty("slot").GetInt32());
            Assert.Equal("Duplicate of question 1. Write a question about a different fact.",
                rejection.GetProperty("reason").GetString());
            Assert.Equal("Completed", job.State);
            Assert.Null(job.Error);
            Assert.Equal(5, job.Quizzes.Length);
            return;
        }

        Assert.Equal("Failed", job.State);
        Assert.Equal("Validating", job.Stage);
        Assert.Equal(4, job.Quizzes.Length);
        var reasons = Assert.Single(job.FailedQuizzes, failure => failure.Kind == "QuickFacts").Reasons;
        if (limit == 0)
        {
            Assert.Equal(["quote_not_found", "bad_slot"], reasons.Select(reason => reason.Code));
        }
        else
        {
            Assert.Equal("duplicate_text", Assert.Single(reasons).Code);
        }
    }

    /// <summary>
    /// Проверяет сохранение источника и журналирование количества исправлений без текста цитаты
    /// </summary>
    [Fact]
    public async Task LogsRepairedQuoteCount()
    {
        const string quote = "Record 01 describes a distinct ‡ event.";
        var (topic, original) = StubGenerator.CreateTopic();
        var fragments = original.Fragments.ToArray();
        fragments[0] = fragments[0] with { Text = $"{quote} The account includes two sentences." };
        topic.AddSnapshot(original.Url, original.RetrievedAt.AddSeconds(1), fragments, original.Images);
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
        db.Add(topic);
        await db.SaveChangesAsync();
        var model = new StubGenerator { Defect = "repair" };
        var log = new ValidationLog();
        await using var app = fixture.CreateFactory().WithWebHostBuilder(builder => builder.UseSetting("Generation:MinTextLength", "1")
            .UseSetting("Llm:BaseUrl", "http://localhost/v1").UseSetting("Llm:Model", "test")
            .ConfigureServices(services => services.AddSingleton<IQuestionGenerator>(model).AddSingleton<ILogger<GenerationWorker>>(log)));
        using var client = app.CreateClient();
        var response = await client.PostAsync($"/topics/{topic.Id}/generate", null);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var job = await WaitAsync(client, response.Headers.Location!.ToString());

        Assert.True(job.State == "Completed", job.Error);
        Assert.Equal(5, model.Requests.Count);
        var entry = Assert.Single(log.Messages, entry => entry.Message.Contains("quote_repaired", StringComparison.Ordinal));
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.EndsWith("quiz QuickFacts, round 0: quote_repaired=1", entry.Message);
        Assert.All(log.Messages, entry =>
        {
            Assert.DoesNotContain(quote, entry.Message);
            Assert.DoesNotContain("Record 01 describes a distinct † event.", entry.Message);
        });
        var quiz = await db.Set<Quiz>().AsNoTracking().SingleAsync(item => item.TopicId == topic.Id && item.Kind == QuizKind.QuickFacts);
        var question = quiz.Questions.First().Content;
        Assert.Equal(quote, question.EvidenceQuote);
        Assert.Equal(fragments[0].Id, question.FragmentId);
    }

    /// <summary>
    /// Читает номера позиций из запроса к модели
    /// </summary>
    private static int[] RequestedSlots(QuestionRequest request) => PromptField(request, "SLOTS").EnumerateArray().Select(item => item.GetProperty("slot").GetInt32()).ToArray();

    /// <summary>
    /// Читает тексты принятых вопросов из запроса и проверяет отсутствие цитат
    /// </summary>
    private static string[] AcceptedTexts(QuestionRequest request) => [.. PromptField(request, "ACCEPTED_QUESTIONS").EnumerateArray().Select(item =>
    {
        Assert.False(item.TryGetProperty("evidenceQuote", out _));
        return item.GetProperty("text").GetString()!;
    })];

    /// <summary>
    /// Читает поле JSON из запроса к модели
    /// </summary>
    private static JsonElement PromptField(QuestionRequest request, string name)
    {
        var prefix = name + ": ";
        var line = request.UserPrompt.Split('\n').Single(value => value.StartsWith(prefix, StringComparison.Ordinal));
        return JsonSerializer.Deserialize<JsonElement>(line[prefix.Length..]);
    }

    /// <summary>
    /// Ошибка записи первого квиза позволяет сохранить последующие типы
    /// </summary>
    [Fact]
    public async Task ContinuesSavingAfterAQuizWriteFails()
    {
        var (topic, _) = StubGenerator.CreateTopic();
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
        db.Add(topic);
        await db.SaveChangesAsync();
        var kind = (int)QuizKind.QuickFacts;
        var check = FormattableString.Invariant($"""ALTER TABLE "Quizzes" ADD CONSTRAINT fail_test_batch CHECK ("TopicId" <> '{topic.Id}' OR "Kind" <> {kind})""");
        await db.Database.ExecuteSqlRawAsync(check);
        await using var app = fixture.CreateFactory().WithWebHostBuilder(builder => builder.UseSetting("Generation:MinTextLength", "1")
            .UseSetting("Llm:BaseUrl", "http://localhost/v1").UseSetting("Llm:Model", "test")
            .ConfigureServices(services => services.AddSingleton<IQuestionGenerator>(new StubGenerator())));
        using var client = app.CreateClient();
        var response = await client.PostAsync($"/topics/{topic.Id}/generate", null);
        var failed = await WaitAsync(client, response.Headers.Location!.ToString());
        Assert.Equal("Saving", failed.Stage);
        Assert.Equal("Failed", failed.State);
        Assert.Equal(4, failed.Quizzes.Length);
        Assert.DoesNotContain(failed.Quizzes, quiz => quiz.Kind == "QuickFacts");
        var failure = Assert.Single(failed.FailedQuizzes);
        Assert.Equal("QuickFacts", failure.Kind);
        Assert.Equal("save_failed", Assert.Single(failure.Reasons).Code);
        Assert.Equal(4, await db.Set<Quiz>().CountAsync(quiz => quiz.TopicId == topic.Id));
    }

    /// <summary>
    /// Восстанавливает прерванную запись с учётом уже сохранённых типов
    /// </summary>
    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    public async Task RecoversInterruptedSaving(int savedCount)
    {
        var (topic, source) = StubGenerator.CreateTopic();
        var job = new GenerationJob(topic.Id);
        var kinds = Enum.GetValues<QuizKind>();
        job.Start();
        job.SourcesFetched(source);
        foreach (var _ in kinds)
            job.RecordQuiz();
        job.Generated();
        job.Validated();

        var model = new StubGenerator();
        var random = new Random(11);
        var saved = new List<Quiz>();
        foreach (var kind in kinds.Take(savedCount))
        {
            var context = QuizContext.Create(source, kind, 8000, random);
            var draft = new QuizDraft(context);
            draft.Accept(await model.GenerateAsync(QuestionPrompt.Build(topic.Title, "English", context, [], []), default), source, []);
            saved.Add(draft.CreateQuiz(source, job.Id, random));
        }
        model.Requests.Clear();
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
            db.AddRange(topic, job);
            db.AddRange(saved);
            await db.SaveChangesAsync();
        }

        await using var app = fixture.CreateFactory().WithWebHostBuilder(builder => builder.UseSetting("Generation:MinTextLength", "1")
            .UseSetting("Llm:BaseUrl", savedCount == 4 ? "http://localhost/v1" : "").UseSetting("Llm:Model", "test")
            .ConfigureServices(services => services.AddSingleton<IQuestionGenerator>(model)));
        using var client = app.CreateClient();
        var completed = await WaitAsync(client, $"/jobs/{job.Id}");
        Assert.Equal("Completed", completed.State);
        Assert.Equal(5, completed.Quizzes.Length);
        Assert.All(saved, quiz => Assert.Contains(completed.Quizzes, link => link.Id == quiz.Id));
        if (savedCount == 4)
            Assert.StartsWith("QUIZ_KIND: MixedChallenge", Assert.Single(model.Requests).UserPrompt);
        else
            Assert.Empty(model.Requests);
    }

    /// <summary>
    /// Ожидает конечного состояния с ограниченным временем
    /// </summary>
    private static async Task<GenerationJobDto> WaitAsync(HttpClient client, string path)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while (true)
        {
            var state = await client.GetFromJsonAsync<GenerationJobDto>(path, timeout.Token);
            if (state!.State is "Failed" or "Completed")
                return state;
            await Task.Delay(50, timeout.Token);
        }
    }

    /// <summary>
    /// Проверяет отсутствие внешних запросов без модели
    /// </summary>
    [Fact]
    public async Task StartsWithoutModel()
    {
        await using var app = fixture.CreateFactory().WithWebHostBuilder(builder => builder.UseSetting("Llm:Model", ""));
        using var client = app.CreateClient();
        Assert.False((await client.GetFromJsonAsync<GenerationStatusDto>("/generation/status"))!.IsConfigured);
        var (topic, _) = DomainFixture.CreateTopic();
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
        db.Add(topic);
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.PostAsync($"/topics/{topic.Id}/generate", null)).StatusCode);
    }

    /// <summary>
    /// Фиксирует первый запрос обработчика, выполненный до постановки задания
    /// </summary>
    private sealed class FirstQueuePoll : DbCommandInterceptor
    {
        /// <summary>
        /// Время завершения первого запроса к очереди
        /// </summary>
        public TaskCompletionSource<long> Completed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <inheritdoc/>
        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("FROM \"GenerationJobs\"", StringComparison.Ordinal))
                Completed.TrySetResult(Stopwatch.GetTimestamp());

            return ValueTask.FromResult(result);
        }
    }

    /// <summary>
    /// Собирает события проверки из обработчика заданий
    /// </summary>
    private sealed class ValidationLog : ILogger<GenerationWorker>
    {
        /// <summary>
        /// Уровень и отформатированный текст каждого события
        /// </summary>
        public ConcurrentQueue<(LogLevel Level, string Message)> Messages { get; } = new();

        /// <inheritdoc/>
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        /// <inheritdoc/>
        public bool IsEnabled(LogLevel logLevel) => true;

        /// <inheritdoc/>
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Enqueue((logLevel, formatter(state, exception)));
    }
}
