using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Features.Generation;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Domain.ValueObjects;
using QuizFactory.IntegrationTests.Persistence.Context;
using QuizFactory.Persistence.Context;
using QuizFactory.Tests.Domain;

namespace QuizFactory.IntegrationTests.Generation;

/// <summary>
/// Проверка очереди, источников, повторов и публикации полного набора
/// </summary>
public sealed class GenerationTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    /// <summary>
    /// Проверяет восстановление, ошибку, повтор и сохранение порядка вариантов
    /// </summary>
    [Fact]
    public async Task RecoversAndRetriesWithProgress()
    {
        var (topic, source) = DomainFixture.CreateTopic();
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
        var model = new StubGenerator { Defect = "multiple" };
        await using var app = fixture.CreateFactory().WithWebHostBuilder(builder => builder.UseSetting("Generation:MinTextLength", "1")
            .UseSetting("Llm:BaseUrl", "http://localhost/v1").UseSetting("Llm:Model", "test")
            .ConfigureServices(services => services.AddSingleton<IQuestionGenerator>(model).AddSingleton(new Random(17))));
        using var client = app.CreateClient();
        var path = $"/jobs/{stale.Id}";
        var failed = await WaitAsync(client, path);
        Assert.Equal("Failed", failed.State);
        Assert.True(failed.Stage == "Validating", failed.Error);
        Assert.Equal(5, failed.CompletedQuizzes);
        Assert.Contains("Quick Facts, question 1: The evidence quote", failed.Error);
        Assert.Contains("Deep Dive, question 1: Incorrect mechanic or difficulty.", failed.Error);
        Assert.Empty(failed.Quizzes);
        var corrections = model.Requests.Skip(5).ToArray();
        Assert.Equal(["QuickFacts", "DeepDive", "QuickFacts", "DeepDive"], corrections.Select(request => request.UserPrompt.Split('\n')[0].Trim().Split(' ')[1]));
        Assert.All(corrections, request => Assert.DoesNotContain("\"slot\":2", request.UserPrompt));
        model.Requests.Clear();
        model.Defect = null;
        var retry = await client.PostAsync(path + "/retry", null);
        Assert.Equal(HttpStatusCode.Accepted, retry.StatusCode);
        Assert.Equal(stale.Id, (await retry.Content.ReadFromJsonAsync<QueuedJobDto>())!.JobId);
        var completed = await WaitAsync(client, path);
        Assert.Equal("Completed", completed.State);
        Assert.Equal(5, completed.Quizzes.Length);
        Assert.Equal(5, model.Requests.Count);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync(path + "/retry", null)).StatusCode);

        await using var read = app.Services.CreateAsyncScope();
        var context = read.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
        var quizzes = await context.Set<Quiz>().AsNoTracking().Where(q => q.GenerationJobId == stale.Id).ToArrayAsync();
        Assert.Equal(5, quizzes.Length);
        var questions = quizzes.SelectMany(q => q.Questions).Select(q => q.Content).ToArray();
        var indices = questions.Where(q => q.Mechanic != Mechanic.TrueFalse).Select(q =>
        {
            Assert.Equal("Alpha", Assert.Single(q.Options, option => option.IsCorrect).Text);
            return Array.FindIndex(q.Options.ToArray(), option => option.IsCorrect);
        }).Distinct().ToArray();
        Assert.True(indices.Length > 1);
        Assert.All(questions.Where(q => q.Mechanic == Mechanic.TrueFalse), q => Assert.Equal(["True", "False"], q.Options.Select(o => o.Text)));
        Assert.All(questions.Where(q => q.Mechanic == Mechanic.ImageReveal), q => Assert.Equal(source.Images.Single(i => i.Id == q.ImageId).Description, q.EvidenceQuote));

        model.Defect = "length";
        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => client.PostAsync($"/topics/{topic.Id}/generate", null)));
        var queued = Assert.Single(results, item => item.StatusCode == HttpStatusCode.Accepted);
        Assert.Single(results, item => item.StatusCode == HttpStatusCode.Conflict);
        var truncated = await WaitAsync(client, queued.Headers.Location!.ToString());
        Assert.Equal("Generating", truncated.Stage);
        Assert.Equal(0, truncated.CompletedQuizzes);
        Assert.Contains("Llm__MaxTokens", truncated.Error);
        Assert.Equal(6, model.Requests.Count);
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
        var (topic, _) = DomainFixture.CreateTopic();
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
        db.Add(topic);
        await db.SaveChangesAsync();
        var model = new StubGenerator { Defect = "progressive" };
        await using var app = fixture.CreateFactory().WithWebHostBuilder(builder => builder.UseSetting("Generation:MinTextLength", "1")
            .UseSetting("Generation:MaxRegenerationRounds", limit.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .UseSetting("Llm:BaseUrl", "http://localhost/v1").UseSetting("Llm:Model", "test")
            .ConfigureServices(services => services.AddSingleton<IQuestionGenerator>(model)));
        using var client = app.CreateClient();
        var response = await client.PostAsync($"/topics/{topic.Id}/generate", null);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var job = await WaitAsync(client, response.Headers.Location!.ToString());

        Assert.Equal(5, job.CompletedQuizzes);
        Assert.Equal(5 + Math.Min(limit, 2), model.Requests.Count);
        var allTexts = Enum.GetValues<QuizKind>().SelectMany(kind => Enumerable.Range(1, 6).Select(slot => $"{kind} question {slot}"));
        if (limit > 0)
        {
            Assert.Equal([1, 2], RequestedSlots(model.Requests[5]));
            var accepted = PromptField(model.Requests[5], "ACCEPTED_QUESTIONS").Deserialize<string[]>()!;
            Assert.Equal(allTexts.Except(["QuickFacts question 1", "QuickFacts question 2"]).Order(), accepted.Order());
        }
        if (limit >= 2)
        {
            var correction = model.Requests[6];
            Assert.Equal([2], RequestedSlots(correction));
            var accepted = PromptField(correction, "ACCEPTED_QUESTIONS").Deserialize<string[]>()!;
            Assert.Equal(allTexts.Except(["QuickFacts question 2"]).Order(), accepted.Order());
            var rejection = Assert.Single(PromptField(correction, "REJECTION_REASONS").EnumerateArray());
            Assert.Equal(2, rejection.GetProperty("slot").GetInt32());
            Assert.Equal("Duplicate of slot 1: \"QuickFacts question 1\". Write a question about a different fact from a different part of the material.",
                rejection.GetProperty("reason").GetString());
            Assert.Equal("Completed", job.State);
            Assert.Null(job.Error);
            Assert.Equal(5, job.Quizzes.Length);
            return;
        }

        Assert.Equal("Failed", job.State);
        Assert.Equal("Validating", job.Stage);
        Assert.Empty(job.Quizzes);
        if (limit == 0)
        {
            Assert.Contains("Quick Facts, question 1: The evidence quote", job.Error);
            Assert.Contains("Quick Facts, question 2: Incorrect mechanic or difficulty.", job.Error);
        }
        else
        {
            Assert.Equal("Quick Facts, question 2: duplicate of question 1.", job.Error);
        }
    }

    /// <summary>
    /// Читает номера позиций из запроса к модели
    /// </summary>
    private static int[] RequestedSlots(QuestionRequest request) => PromptField(request, "SLOTS").EnumerateArray().Select(item => item.GetProperty("slot").GetInt32()).ToArray();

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
    /// Ошибка записи последнего типа откатывает все пять викторин
    /// </summary>
    [Fact]
    public async Task RollsBackEntireBatch()
    {
        var (topic, _) = DomainFixture.CreateTopic();
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
        db.Add(topic);
        await db.SaveChangesAsync();
        var kind = (int)QuizKind.MixedChallenge;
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
        Assert.Empty(failed.Quizzes);
        Assert.False(await db.Set<Quiz>().AnyAsync(quiz => quiz.TopicId == topic.Id));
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
        await using var app = fixture.CreateFactory();
        using var client = app.CreateClient();
        Assert.False((await client.GetFromJsonAsync<GenerationStatusDto>("/generation/status"))!.IsConfigured);
        var (topic, _) = DomainFixture.CreateTopic();
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
        db.Add(topic);
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.PostAsync($"/topics/{topic.Id}/generate", null)).StatusCode);
    }
}
