using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Features.Play;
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
/// Проверяет игровой HTTP-контракт и сохранение попыток в PostgreSQL
/// </summary>
public sealed class PlayApiTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    /// <summary>
    /// Проверяет видимость готовых квизов и размер включённого пула
    /// </summary>
    [Fact]
    public async Task CatalogReturnsReadyQuizzesWithEnabledPoolSize()
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var published = DomainFixture.CreateQuiz(source);
        published.SetQuestionEnabled(published.Questions.Last().Id, false);
        published.MarkReady();
        var draft = DomainFixture.CreateQuiz(source, QuizKind.DeepDive);
        await SaveAsync(topic, published, draft);

        await using var app = fixture.CreateFactory();
        using var client = app.CreateClient();
        SetPlayer(client);
        var catalog = Assert.IsType<PlayQuizDto[]>(await client.GetFromJsonAsync<PlayQuizDto[]>("/play/quizzes"));
        Assert.Contains(new PlayQuizDto(published.Id, "QuickFacts", topic.Title, 5), catalog);
        Assert.DoesNotContain(catalog, item => item.Id == draft.Id);
        using var unready = await client.PostAsync($"/play/quizzes/{draft.Id}/attempts", null);
        await AssertProblemAsync(unready, HttpStatusCode.Conflict, "quiz_not_ready");
        using var missing = await client.PostAsync($"/play/quizzes/{Guid.NewGuid()}/attempts", null);
        await AssertProblemAsync(missing, HttpStatusCode.NotFound, "quiz_not_found");
    }

    /// <summary>
    /// Проверяет валидацию заголовка и изоляцию чужой попытки
    /// </summary>
    [Fact]
    public async Task RejectsInvalidPlayerAndHidesForeignAttempt()
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source);
        quiz.MarkReady();
        await SaveAsync(topic, quiz);

        await using var app = fixture.CreateFactory();
        using var client = app.CreateClient();
        using var missingHeader = await client.GetAsync("/play/quizzes");
        await AssertProblemAsync(missingHeader, HttpStatusCode.BadRequest, "invalid_player_id");
        foreach (var header in new[] { "bad-id", Guid.Empty.ToString() })
        {
            client.DefaultRequestHeaders.Remove("X-Player-Id");
            client.DefaultRequestHeaders.Add("X-Player-Id", header);
            using var invalidHeader = await client.GetAsync("/play/quizzes");
            await AssertProblemAsync(invalidHeader, HttpStatusCode.BadRequest, "invalid_player_id");
        }

        SetPlayer(client);
        var attempt = await StartAsync(client, quiz.Id);
        var question = Assert.IsType<PlayQuestionDto>(attempt.CurrentQuestion);
        var path = $"/attempts/{attempt.AttemptId}";
        using var invalidAnswer = await client.PostAsJsonAsync(path + "/answer", new { questionId = question.QuestionId });
        await AssertProblemAsync(invalidAnswer, HttpStatusCode.BadRequest, "validation_failed");
        using var outOfRange = await client.PostAsJsonAsync(path + "/answer", new { questionId = question.QuestionId, optionIndex = 4 });
        await AssertProblemAsync(outOfRange, HttpStatusCode.BadRequest, "invalid_option_index");
        using var nonImage = await client.PostAsJsonAsync(path + "/reveal", new { questionId = question.QuestionId, expectedRevealCount = 0 });
        await AssertProblemAsync(nonImage, HttpStatusCode.Conflict, "reveal_unavailable");

        SetPlayer(client);
        using var foreignState = await client.GetAsync(path);
        await AssertProblemAsync(foreignState, HttpStatusCode.NotFound, "attempt_not_found");
        using var foreignResult = await client.GetAsync(path + "/result");
        await AssertProblemAsync(foreignResult, HttpStatusCode.NotFound, "attempt_not_found");
        using var foreignAnswer = await client.PostAsJsonAsync(path + "/answer", new { questionId = question.QuestionId, optionIndex = 0 });
        await AssertProblemAsync(foreignAnswer, HttpStatusCode.NotFound, "attempt_not_found");
        using var foreignReveal = await client.PostAsJsonAsync(path + "/reveal", new { questionId = question.QuestionId, expectedRevealCount = 0 });
        await AssertProblemAsync(foreignReveal, HttpStatusCode.NotFound, "attempt_not_found");
    }

    /// <summary>
    /// Проверяет скрытие описания, подключаемую сложность и сохранённый предел раскрытий
    /// </summary>
    [Fact]
    public async Task ResumesImageQuestionWithoutLeakingStoredDescription()
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source, QuizKind.PictureGuess);
        quiz.MarkReady();
        await SaveAsync(topic, quiz);

        var player = Guid.NewGuid();
        await using var app = fixture.CreateFactory().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Replace(ServiceDescriptor.Singleton<IStartingDifficultyProvider>(new TestStartingDifficultyProvider(player)))));
        using var client = app.CreateClient();
        SetPlayer(client, player);
        var state = await StartAsync(client, quiz.Id);
        var question = Assert.IsType<PlayQuestionDto>(state.CurrentQuestion);
        Assert.Equal(3, question.TargetDifficulty);
        Assert.Equal(3, question.ServedDifficulty);
        var content = quiz.FindQuestion(question.QuestionId).Content;
        var image = source.Images.Single(item => item.Id == content.ImageId);
        var path = $"/attempts/{state.AttemptId}";

        using var premature = await client.GetAsync(path + "/result");
        await AssertProblemAsync(premature, HttpStatusCode.Conflict, "result_not_ready");
        using var first = await client.PostAsJsonAsync(path + "/reveal", new { questionId = question.QuestionId, expectedRevealCount = 0 });
        Assert.Equal(1, (await ReadAsync<AttemptStateDto>(first)).CurrentQuestion?.RevealCount);
        using var duplicate = await client.PostAsJsonAsync(path + "/reveal", new { questionId = question.QuestionId, expectedRevealCount = 0 });
        await AssertProblemAsync(duplicate, HttpStatusCode.Conflict, "reveal_conflict");

        using var resumedClient = app.CreateClient();
        SetPlayer(resumedClient, player);
        var json = await resumedClient.GetFromJsonAsync<JsonElement>(path);
        var resumed = json.GetProperty("currentQuestion");
        Assert.Equal(question.QuestionId, resumed.GetProperty("questionId").GetGuid());
        Assert.Equal(1, resumed.GetProperty("revealCount").GetInt32());
        Assert.Equal("Image to identify", resumed.GetProperty("imageAlt").GetString());
        Assert.Equal(image.Url.OriginalString, resumed.GetProperty("imageUrl").GetString());
        var serialized = JsonSerializer.Serialize(resumed, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        Assert.DoesNotContain(image.Description, serialized, StringComparison.Ordinal);
        Assert.DoesNotContain("isCorrect", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("evidence", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("attribution", serialized, StringComparison.OrdinalIgnoreCase);

        using var second = await resumedClient.PostAsJsonAsync(path + "/reveal", new { questionId = question.QuestionId, expectedRevealCount = 1 });
        Assert.Equal(2, (await ReadAsync<AttemptStateDto>(second)).CurrentQuestion?.RevealCount);
        using var third = await resumedClient.PostAsJsonAsync(path + "/reveal", new { questionId = question.QuestionId, expectedRevealCount = 2 });
        await AssertProblemAsync(third, HttpStatusCode.Conflict, "reveal_unavailable");

        var answer = await AnswerAsync(resumedClient, state.AttemptId, question.QuestionId, 0);
        Assert.Equal(50, answer.Feedback.Points);
        Assert.Equal(image.Description, answer.Feedback.EvidenceQuote);
        Assert.Equal(source.Fragments[0].Text, answer.Feedback.Fragment.Text);
        Assert.Equal(new PlayImageAttributionDto(image.Author, image.License, image.FilePage), answer.Feedback.ImageAttribution);
        Assert.Equal(source.Url, answer.Feedback.SourceUrl);
        Assert.Equal(0, answer.State.CurrentQuestion?.RevealCount);
        Assert.Equal(3, answer.State.CurrentQuestion?.TargetDifficulty);
        using var stale = await resumedClient.PostAsJsonAsync(path + "/reveal", new { questionId = question.QuestionId, expectedRevealCount = 2 });
        await AssertProblemAsync(stale, HttpStatusCode.Conflict, "question_not_current");
    }

    /// <summary>
    /// Проверяет, что запоздалые запросы для первого вопроса не меняют второй
    /// </summary>
    [Fact]
    public async Task RejectsStaleAnswerAndRevealAfterMovingToQuestionTwo()
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source, QuizKind.PictureGuess);
        quiz.MarkReady();
        await SaveAsync(topic, quiz);

        await using var app = fixture.CreateFactory();
        using var firstTab = app.CreateClient();
        using var secondTab = app.CreateClient();
        var player = Guid.NewGuid();
        SetPlayer(firstTab, player);
        SetPlayer(secondTab, player);
        var state = await StartAsync(firstTab, quiz.Id);
        var questionId = Assert.IsType<PlayQuestionDto>(state.CurrentQuestion).QuestionId;
        var firstAnswer = await AnswerAsync(firstTab, state.AttemptId, questionId, 0);
        var next = Assert.IsType<PlayQuestionDto>(firstAnswer.State.CurrentQuestion);
        var path = $"/attempts/{state.AttemptId}";

        using var repeated = await secondTab.PostAsJsonAsync(path + "/answer", new { questionId, optionIndex = 0 });
        await AssertProblemAsync(repeated, HttpStatusCode.Conflict, "question_not_current");
        await AssertStillOnQuestionTwoAsync();

        using var reveal = await secondTab.PostAsJsonAsync(path + "/reveal", new { questionId, expectedRevealCount = 0 });
        await AssertProblemAsync(reveal, HttpStatusCode.Conflict, "question_not_current");
        await AssertStillOnQuestionTwoAsync();

        async Task AssertStillOnQuestionTwoAsync()
        {
            var resumed = Assert.IsType<AttemptStateDto>(await secondTab.GetFromJsonAsync<AttemptStateDto>(path));
            Assert.Equal(1, resumed.AnsweredCount);
            Assert.Equal(150, resumed.Score);
            var current = Assert.IsType<PlayQuestionDto>(resumed.CurrentQuestion);
            Assert.Equal(next.QuestionId, current.QuestionId);
            Assert.Equal(2, current.Position);
            Assert.Equal(0, current.RevealCount);
        }
    }

    /// <summary>
    /// Проверяет, что гонка ответов сохраняет одно начисление и одну выдачу
    /// </summary>
    [Fact]
    public async Task RecordsOneAnswerUnderConcurrentRequests()
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source);
        quiz.MarkReady();
        await SaveAsync(topic, quiz);

        await using var app = fixture.CreateFactory();
        using var client = app.CreateClient();
        SetPlayer(client);
        var state = await StartAsync(client, quiz.Id);
        var questionId = Assert.IsType<PlayQuestionDto>(state.CurrentQuestion).QuestionId;
        var path = $"/attempts/{state.AttemptId}";
        var answer = new { questionId, optionIndex = 0 };
        var first = client.PostAsJsonAsync(path + "/answer", answer);
        var second = client.PostAsJsonAsync(path + "/answer", answer);
        using var firstResponse = await first;
        using var secondResponse = await second;

        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }, new[] { firstResponse.StatusCode, secondResponse.StatusCode }.Order());
        var rejected = firstResponse.StatusCode == HttpStatusCode.Conflict ? firstResponse : secondResponse;
        await AssertProblemAsync(rejected, HttpStatusCode.Conflict, "question_not_current");
        var resumed = Assert.IsType<AttemptStateDto>(await client.GetFromJsonAsync<AttemptStateDto>(path));
        Assert.Equal(100, resumed.Score);
        Assert.Equal(1, resumed.AnsweredCount);
        Assert.Equal(1, resumed.CurrentStreak);
        Assert.Equal(2, resumed.CurrentQuestion?.Position);
        Assert.Equal(3, resumed.CurrentQuestion?.TargetDifficulty);
    }

    /// <summary>
    /// Проверяет согласованность начисления и счётчика при гонке ответа с раскрытием
    /// </summary>
    [Fact]
    public async Task ConcurrentRevealNeverAffectsTheNextQuestion()
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source, QuizKind.PictureGuess);
        quiz.MarkReady();
        await SaveAsync(topic, quiz);

        await using var app = fixture.CreateFactory();
        using var client = app.CreateClient();
        SetPlayer(client);
        var state = await StartAsync(client, quiz.Id);
        var questionId = Assert.IsType<PlayQuestionDto>(state.CurrentQuestion).QuestionId;
        var path = $"/attempts/{state.AttemptId}";
        var revealTask = client.PostAsJsonAsync(path + "/reveal", new { questionId, expectedRevealCount = 0 });
        var answerTask = client.PostAsJsonAsync(path + "/answer", new { questionId, optionIndex = 0 });
        using var reveal = await revealTask;
        using var response = await answerTask;

        Assert.Contains(reveal.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
        var answer = response.StatusCode == HttpStatusCode.Conflict
            ? await AnswerAsync(client, state.AttemptId, questionId, 0)
            : await ReadAsync<AnswerResponseDto>(response);
        Assert.Equal(reveal.StatusCode == HttpStatusCode.OK ? 100 : 150, answer.Feedback.Points);
        Assert.Equal(answer.Feedback.Points, answer.State.Score);
        Assert.Equal(0, answer.State.CurrentQuestion?.RevealCount);
    }

    /// <summary>
    /// Проверяет штраф первым ответом, итоговый счёт и обе серии
    /// </summary>
    [Fact]
    public async Task RunningAndFinalScoresUseTheSamePenaltyRule()
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source, QuizKind.TrueOrFalse);
        quiz.MarkReady();
        await SaveAsync(topic, quiz);

        await using var app = fixture.CreateFactory();
        using var client = app.CreateClient();
        SetPlayer(client);
        var state = await StartAsync(client, quiz.Id);
        var questionIds = new HashSet<Guid>();
        for (var index = 0; index < Attempt.QuestionLimit; index++)
        {
            var question = Assert.IsType<PlayQuestionDto>(state.CurrentQuestion);
            Assert.True(questionIds.Add(question.QuestionId));
            var options = quiz.FindQuestion(question.QuestionId).Content.Options;
            var option = Enumerable.Range(0, options.Length).Single(item => options[item].IsCorrect == (index != 0));
            var response = await AnswerAsync(client, state.AttemptId, question.QuestionId, option);
            Assert.Equal(index == 0 ? -50 : 100, response.Feedback.Points);
            Assert.Equal(source.Url, response.Feedback.SourceUrl);
            state = response.State;
            Assert.Equal(Math.Max(0, index * 100 - 50), state.Score);
            Assert.Equal(index, state.CurrentStreak);
        }

        Assert.True(state.IsCompleted);
        Assert.Null(state.CurrentQuestion);
        var result = Assert.IsType<AttemptResultDto>(await client.GetFromJsonAsync<AttemptResultDto>($"/attempts/{state.AttemptId}/result"));
        Assert.Equal(state.Score, result.Score);
        Assert.Equal(250, result.Score);
        Assert.Equal(400, result.MaximumScore);
        Assert.Equal(3, result.BestStreak);
        Assert.Equal(-50, result.Questions[0].Points);
        Assert.Equal(4, result.Questions.Count);
        Assert.Equal(new[] { 2, 1, 2, 3 }, result.Questions.Select(question => question.TargetDifficulty));
        Assert.All(result.Questions, question =>
        {
            Assert.Equal(source.Url, question.SourceUrl);
            Assert.Equal("проверяемой цитатой", question.EvidenceQuote);
        });
    }

    /// <summary>
    /// Проверяет снимок открытой попытки после правки и повторной публикации
    /// </summary>
    [Fact]
    public async Task ReviewUsesSnapshotAndNewAttemptUsesPublishedEdit()
    {
        var (topic, source) = DomainFixture.CreateTopic();
        var quiz = DomainFixture.CreateQuiz(source);
        quiz.MarkReady();
        await SaveAsync(topic, quiz);

        await using var app = fixture.CreateFactory();
        using var client = app.CreateClient();
        SetPlayer(client);
        var previous = await StartAsync(client, quiz.Id);
        var original = Assert.IsType<PlayQuestionDto>(previous.CurrentQuestion);

        var path = $"/quizzes/{quiz.Id}";
        var revisedOptions = new[] { "Alpha", "Beta", "Gamma", "Delta" }
            .Select((text, index) => new { text, isCorrect = index == 1 }).ToArray();
        using var edit = await client.PutAsJsonAsync(path + $"/questions/{original.QuestionId}",
            new { version = quiz.Version, text = "Edited question", options = revisedOptions });
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        using var ready = await client.PostAsJsonAsync(path + "/ready", new { version = quiz.Version + 1 });
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);

        var next = await StartAsync(client, quiz.Id);
        Assert.NotEqual(previous.AttemptId, next.AttemptId);
        Assert.Equal("Edited question", next.CurrentQuestion?.Text);
        var revisedAnswer = await AnswerAsync(client, next.AttemptId, original.QuestionId, 1);
        Assert.Equal("Beta", revisedAnswer.Feedback.CorrectOption.Text);
        Assert.True(revisedAnswer.Feedback.IsCorrect);

        var current = previous;
        while (current.CurrentQuestion is { } question)
            current = (await AnswerAsync(client, current.AttemptId, question.QuestionId, 0)).State;

        var result = Assert.IsType<AttemptResultDto>(await client.GetFromJsonAsync<AttemptResultDto>($"/attempts/{previous.AttemptId}/result"));
        Assert.Equal(original.Text, result.Questions[0].Text);
        Assert.Equal(original.Options[0], result.Questions[0].CorrectOption.Text);
        Assert.Equal(original.ServedDifficulty, result.Questions[0].ServedDifficulty);
        Assert.Equal(400, result.Score);
        Assert.Equal(4, result.BestStreak);
    }

    /// <summary>
    /// Сохраняет тему и квизы для теста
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
    /// Устанавливает заголовок конкретного или нового игрока
    /// </summary>
    private static void SetPlayer(HttpClient client, Guid? id = null)
    {
        client.DefaultRequestHeaders.Remove("X-Player-Id");
        client.DefaultRequestHeaders.Add("X-Player-Id", (id ?? Guid.NewGuid()).ToString());
    }

    /// <summary>
    /// Создаёт попытку и проверяет адрес сохранённого состояния
    /// </summary>
    private static async Task<AttemptStateDto> StartAsync(HttpClient client, Guid quizId)
    {
        using var response = await client.PostAsync($"/play/quizzes/{quizId}/attempts", null);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var state = Assert.IsType<AttemptStateDto>(await response.Content.ReadFromJsonAsync<AttemptStateDto>());
        Assert.EndsWith($"/attempts/{state.AttemptId}", response.Headers.Location?.ToString());
        return state;
    }

    /// <summary>
    /// Записывает правильный или ошибочный ответ
    /// </summary>
    private static async Task<AnswerResponseDto> AnswerAsync(HttpClient client, Guid attemptId, Guid questionId, int optionIndex)
    {
        using var response = await client.PostAsJsonAsync($"/attempts/{attemptId}/answer", new { questionId, optionIndex });
        return await ReadAsync<AnswerResponseDto>(response);
    }

    /// <summary>
    /// Считывает успешный JSON-ответ
    /// </summary>
    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return Assert.IsType<T>(await response.Content.ReadFromJsonAsync<T>());
    }

    /// <summary>
    /// Сверяет HTTP-статус и стабильный код ошибки
    /// </summary>
    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(code, problem.GetProperty("code").GetString());
    }

    /// <summary>
    /// Возвращает уровень 3 только для переданного тестового игрока
    /// </summary>
    private sealed class TestStartingDifficultyProvider(Guid expectedPlayer) : IStartingDifficultyProvider
    {
        /// <inheritdoc/>
        public Task<int> GetAsync(Guid playerId, CancellationToken cancellationToken) => Task.FromResult(playerId == expectedPlayer ? 3 : 1);
    }
}
