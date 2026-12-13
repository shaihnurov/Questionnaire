using Microsoft.Extensions.DependencyInjection;
using QuizFactory.Application.Features.Quizzes;
using QuizFactory.Application.Features.Topics;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.IntegrationTests.Persistence.Context;
using QuizFactory.Persistence.Context;
using QuizFactory.Tests.Domain;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace QuizFactory.IntegrationTests.Api;

/// <summary>
/// Проверяет контракт и сохранение правок редактора на PostgreSQL
/// </summary>
public sealed class QuizzesApiTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    /// <summary>
    /// Проверяет исходную ревизию, правку, порог готовности и конфликт после публикации
    /// </summary>
    [Fact]
    public async Task EditsAndPublishesFourQuestionPictureQuiz()
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var pool = DomainFixture.Pool(source, QuizKind.PictureGuess).Take(4).Select((question, index) => question with { Difficulty = index % 3 + 1 });
        var quiz = new Quiz(source, QuizKind.PictureGuess, pool);
        var textQuiz = DomainFixture.CreateQuiz(source);
        topic.AddSnapshot(new Uri("https://example.test/other-revision"), source.RetrievedAt.AddDays(1), source.Fragments, source.Images);
        await SaveAsync(topic, quiz, textQuiz);

        await using var app = fixture.CreateFactory();
        using var client = app.CreateClient();
        var path = $"/quizzes/{quiz.Id}";
        var original = Assert.IsType<QuizDetailsDto>(await client.GetFromJsonAsync<QuizDetailsDto>(path));
        Assert.Equal("Draft", original.Status);
        Assert.Equal(0, original.Version);
        Assert.Equal(new QuizTopicDto(topic.Id, topic.Title), original.Topic);
        Assert.Equal(new QuizSourceSnapshotDto(source.Id, source.Url), original.SourceSnapshot);
        Assert.Equal(quiz.Questions.Select(question => question.Id), original.Questions.Select(question => question.Id));
        var question = original.Questions[0];
        var expectedImage = source.Images[0];
        Assert.Equal(new QuizImageDto(expectedImage.Id, expectedImage.Url, expectedImage.Description, expectedImage.Author, expectedImage.License, expectedImage.FilePage),
            question.Image);
        Assert.Equal(expectedImage.Description, question.EvidenceQuote);
        Assert.Equal(source.Fragments[0].Text, question.Fragment.Text);

        var textDetails = Assert.IsType<QuizDetailsDto>(await client.GetFromJsonAsync<QuizDetailsDto>($"/quizzes/{textQuiz.Id}"));
        Assert.All(textDetails.Questions, item =>
        {
            Assert.Null(item.Image);
            Assert.Contains(item.EvidenceQuote, item.Fragment.Text);
        });
        var details = Assert.IsType<TopicDetailsDto>(await client.GetFromJsonAsync<TopicDetailsDto>($"/topics/{topic.Id}"));
        Assert.Equal(2, details.Quizzes.Count);
        Assert.Contains(details.Quizzes, item => item.Id == quiz.Id && item.Status == "Draft");
        Assert.Contains(details.Quizzes, item => item.Id == textQuiz.Id);

        var questionPath = $"{path}/questions/{question.Id}";
        AnswerOptionDto[] options = [new("A", false), new("Changed answer", true), new("C", false), new("D", false)];
        using var update = await client.PutAsJsonAsync(questionPath, new { version = 0, text = "Edited image question", options });
        Assert.Equal(new QuizMutationDto(quiz.Id, "Editing", 1), await ReadMutationAsync(update));

        var reloaded = Assert.IsType<QuizDetailsDto>(await client.GetFromJsonAsync<QuizDetailsDto>(path));
        var edited = reloaded.Questions[0];
        Assert.Equal("Edited image question", edited.Text);
        Assert.Equal(options.AsEnumerable(), edited.Options);
        Assert.Equal(question.Difficulty, edited.Difficulty);
        Assert.Equal(question.Mechanic, edited.Mechanic);
        Assert.Equal(question.Fragment, edited.Fragment);
        Assert.Equal(question.EvidenceQuote, edited.EvidenceQuote);
        Assert.Equal(question.Image, edited.Image);
        using var noChange = await client.PutAsJsonAsync(questionPath, new { version = 1, text = edited.Text, options });
        Assert.Equal(new QuizMutationDto(quiz.Id, "Editing", 1), await ReadMutationAsync(noChange));

        using var disable = await client.PostAsJsonAsync(questionPath + "/disable", new { version = 1 });
        Assert.Equal(new QuizMutationDto(quiz.Id, "Editing", 2), await ReadMutationAsync(disable));
        var disabled = Assert.IsType<QuizDetailsDto>(await client.GetFromJsonAsync<QuizDetailsDto>(path));
        Assert.False(disabled.Questions[0].IsEnabled);

        using var tooFew = await client.PostAsJsonAsync(path + "/ready", new { version = 2 });
        var readiness = await ReadProblemAsync(tooFew, HttpStatusCode.UnprocessableEntity, "insufficient_enabled_questions");
        Assert.Equal(4, readiness.GetProperty("requiredEnabledQuestions").GetInt32());
        Assert.Equal(3, readiness.GetProperty("enabledQuestions").GetInt32());

        using var enable = await client.PostAsJsonAsync(questionPath + "/enable", new { version = 2 });
        Assert.Equal(new QuizMutationDto(quiz.Id, "Editing", 3), await ReadMutationAsync(enable));
        using var ready = await client.PostAsJsonAsync(path + "/ready", new { version = 3 });
        Assert.Equal(new QuizMutationDto(quiz.Id, "ReadyForPublication", 4), await ReadMutationAsync(ready));
        using var sameReady = await client.PostAsJsonAsync(path + "/ready", new { version = 4 });
        Assert.Equal(new QuizMutationDto(quiz.Id, "ReadyForPublication", 4), await ReadMutationAsync(sameReady));

        using var staleUpdate = await client.PutAsJsonAsync(questionPath, new { version = 3, text = edited.Text, options });
        await ReadProblemAsync(staleUpdate, HttpStatusCode.Conflict, "quiz_version_conflict");
        foreach (var action in new[] { questionPath + "/disable", questionPath + "/enable", path + "/ready" })
        {
            using var stale = await client.PostAsJsonAsync(action, new { version = 3 });
            await ReadProblemAsync(stale, HttpStatusCode.Conflict, "quiz_version_conflict");
        }

        using var disableReady = await client.PostAsJsonAsync(questionPath + "/disable", new { version = 4 });
        Assert.Equal(new QuizMutationDto(quiz.Id, "Editing", 5), await ReadMutationAsync(disableReady));
    }

    /// <summary>
    /// Проверяет, что неизвестные идентификаторы не позволяют записать правку в другой квиз
    /// </summary>
    [Fact]
    public async Task RejectsMissingQuizAndForeignQuestion()
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source);
        var other = DomainFixture.CreateQuiz(source);
        await SaveAsync(topic, quiz, other);

        await using var app = fixture.CreateFactory();
        using var client = app.CreateClient();
        using var missing = await client.GetAsync($"/quizzes/{Guid.NewGuid()}");
        await ReadProblemAsync(missing, HttpStatusCode.NotFound, "quiz_not_found");
        using var foreign = await client.PostAsJsonAsync($"/quizzes/{quiz.Id}/questions/{other.Questions.First().Id}/disable", new { version = 0 });
        await ReadProblemAsync(foreign, HttpStatusCode.NotFound, "question_not_found");
    }

    /// <summary>
    /// Проверяет порядок викторин по времени задания и сохранение викторин без задания
    /// </summary>
    [Fact]
    public async Task ListsGeneratedQuizzesNewestFirstAndKeepsQuizzesWithoutJobs()
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var older = new GenerationJob(topic.Id);
        older.Start();
        older.Fail("Generation stopped.");
        var newer = new GenerationJob(topic.Id);
        newer.Start();
        newer.Fail("Generation stopped.");
        var olderTime = DomainFixture.Now;
        var newerTime = olderTime.AddMinutes(1);
        var first = DomainFixture.CreateQuiz(source, QuizKind.DeepDive, newer.Id);
        var second = DomainFixture.CreateQuiz(source, QuizKind.TrueOrFalse, older.Id);
        var standalone = DomainFixture.CreateQuiz(source, QuizKind.QuickFacts);
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
            db.AddRange(topic, older, newer, first, second, standalone);
            db.Entry(older).Property(job => job.QueuedAt).CurrentValue = olderTime;
            db.Entry(newer).Property(job => job.QueuedAt).CurrentValue = newerTime;
            await db.SaveChangesAsync();
        }

        await using var app = fixture.CreateFactory();
        using var client = app.CreateClient();
        var details = Assert.IsType<TopicDetailsDto>(await client.GetFromJsonAsync<TopicDetailsDto>($"/topics/{topic.Id}"));
        Assert.Equal<QuizSummaryDto>([
            new(first.Id, "DeepDive", "Draft", newerTime),
            new(second.Id, "TrueOrFalse", "Draft", olderTime),
            new(standalone.Id, "QuickFacts", "Draft", null)
        ], details.Quizzes);
    }

    /// <summary>
    /// Сохраняет тему и викторины в изолированной тестовой базе
    /// </summary>
    private async Task SaveAsync(Topic topic, params Quiz[] quizzes)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QuizFactoryDbContext>();
        db.Add(topic);
        db.AddRange(quizzes);
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Проверяет успешный ответ команды
    /// </summary>
    private static async Task<QuizMutationDto> ReadMutationAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return Assert.IsType<QuizMutationDto>(await response.Content.ReadFromJsonAsync<QuizMutationDto>());
    }

    /// <summary>
    /// Проверяет код HTTP и программный код ошибки
    /// </summary>
    private static async Task<JsonElement> ReadProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(code, problem.GetProperty("code").GetString());
        return problem;
    }
}
