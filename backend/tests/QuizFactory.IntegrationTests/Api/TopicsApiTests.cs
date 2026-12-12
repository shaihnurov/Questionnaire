using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Application.Features.Topics;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.ValueObjects;
using QuizFactory.Infrastructure.Topics;
using QuizFactory.IntegrationTests.Infrastructure.Topics;
using QuizFactory.IntegrationTests.Persistence.Context;

namespace QuizFactory.IntegrationTests.Api;

/// <summary>
/// Проверяет хранение рейтинга и снимков через HTTP
/// </summary>
public sealed class TopicsApiTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    /// <summary>
    /// Повторы, сбои источника и смена рейтинга сохраняют существующие материалы
    /// </summary>
    [Fact]
    public async Task PreservesTopicsAndSnapshotsAcrossRefreshAndSourceFailures()
    {
        using var source = new RecordingTransport();
        await using var app = postgres.CreateFactory().WithWebHostBuilder(builder => builder.ConfigureServices(services => services
            .AddHttpClient<ITopicSource, WikipediaTopicSource>(client =>
                client.DefaultRequestHeaders.UserAgent.ParseAdd("QuestionnaireFactoryTests/1.0 (https://example.org/contact)"))
            .ConfigurePrimaryHttpMessageHandler(() => source)));
        using var client = app.CreateClient();
        var demoId = await AddDemoAsync(app.Services);

        var firstRefreshes = await Task.WhenAll(RefreshAsync(client), RefreshAsync(client));
        var first = Assert.Single(firstRefreshes[0], item => !item.IsDemo);
        Assert.Equal(first.Id, Assert.Single(firstRefreshes[1], item => !item.IsDemo).Id);
        Assert.True(first.ViewHistory.Count > 1);

        source.MaterialsUnavailable = true;
        await AssertUnavailableAsync(await client.GetAsync($"/topics/{first.Id}"));

        source.MaterialsUnavailable = false;
        var openings = await Task.WhenAll(
            client.GetFromJsonAsync<TopicDetailsDto>($"/topics/{first.Id}"),
            client.GetFromJsonAsync<TopicDetailsDto>($"/topics/{first.Id}"));
        var snapshot = Assert.IsType<TopicSnapshotDto>(openings[0]?.Snapshot);
        Assert.Equal("You Can See Everything", first.Title);
        Assert.Empty(snapshot.Images);
        Assert.False(openings[0]!.IsEligible);
        Assert.Equal($"Not enough freely licensed images: 0 of 4. Not enough text: {snapshot.Fragments.Single().Text.Length} of 8000 characters.", openings[0]!.IneligibilityReason);
        Assert.Equal(snapshot.Id, openings[1]?.Snapshot?.Id);

        source.SetRanking("2026-12-08Z", 84163385, 500);
        var repeated = Assert.Single(await RefreshAsync(client), item => !item.IsDemo);
        Assert.Equal(first.Id, repeated.Id);
        Assert.Equal(500, repeated.Views);
        Assert.Equal(first.ViewHistory.Count, repeated.ViewHistory.Count);

        source.SetRanking("2026-12-09Z", 2139900, 60);
        var current = Assert.Single(await RefreshAsync(client), item => !item.IsDemo);
        source.SetRanking("2026-12-08Z", 84163385, 500);
        Assert.Equal(current.Id, Assert.Single(await RefreshAsync(client), item => !item.IsDemo).Id);

        source.RankingUnavailable = true;
        source.MaterialsUnavailable = true;
        await AssertUnavailableAsync(await client.PostAsync("/topics/refresh", null));
        var listed = await client.GetFromJsonAsync<TopicSummaryDto[]>("/topics");
        Assert.Contains(listed!, item => item.Id == current.Id);
        Assert.Contains(listed!, item => item.IsDemo && item.Id == demoId);
        Assert.Equal(snapshot.Id, (await client.GetFromJsonAsync<TopicDetailsDto>($"/topics/{first.Id}"))?.Snapshot?.Id);
        await using var configured = app.WithWebHostBuilder(builder => builder.UseSetting("Generation:MinImages", "1").UseSetting("Generation:MinTextLength", "5"));
        using var configuredClient = configured.CreateClient();
        var demo = await configuredClient.GetFromJsonAsync<TopicDetailsDto>($"/topics/{demoId}");
        Assert.False(demo!.IsEligible);
        Assert.Equal("Not enough freely licensed images: 1 of 4.", demo.IneligibilityReason);
        Assert.Equal("Земля", Assert.Single(demo.Snapshot!.Images).Description);
        using var missing = await client.GetAsync($"/topics/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var scope = app.Services.CreateScope();
        var stored = await scope.ServiceProvider.GetRequiredService<ITopicRepository>().GetAsync(first.Id, CancellationToken.None);
        Assert.Single(stored!.Snapshots);
    }

    /// <summary>
    /// Добавляет демонстрационную тему со снимком в тестовую базу
    /// </summary>
    private static async Task<Guid> AddDemoAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var demo = new Topic("Demo", 1, isDemo: true);
        var image = new SourceImage(Guid.NewGuid(), new Uri("https://example.org/earth.jpg"), "NASA", "Public domain", new Uri("https://example.org/file"), "Земля");
        demo.AddSnapshot(new Uri("https://example.org/demo"), DateTimeOffset.UtcNow, [new SourceFragment(Guid.NewGuid(), 1, "Текст")], [image]);
        scope.ServiceProvider.GetRequiredService<ITopicRepository>().Add(demo);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(CancellationToken.None);
        return demo.Id;
    }

    /// <summary>
    /// Публикует рейтинг и читает ответ API
    /// </summary>
    private static async Task<TopicSummaryDto[]> RefreshAsync(HttpClient client)
    {
        using var response = await client.PostAsync("/topics/refresh", null);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TopicSummaryDto[]>())!;
    }

    /// <summary>
    /// Проверяет контракт ошибки источника
    /// </summary>
    private static async Task AssertUnavailableAsync(HttpResponseMessage response)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("topic_source_unavailable", problem.GetProperty("code").GetString());
        }
    }

    /// <summary>
    /// Воспроизводит ответы Wikipedia, меняя рейтинг по сценарию теста
    /// </summary>
    private sealed class RecordingTransport : HttpMessageHandler
    {
        /// <summary>
        /// Записанная позиция статьи, которую открывает тест
        /// </summary>
        private readonly JsonNode _entry = JsonNode.Parse(WikipediaTopicSourceTests.Fixture("featured"))!["mostread"]!["articles"]!.AsArray()
            .Single(item => item!["pageid"]!.GetValue<long>() == 84163385)!;

        /// <summary>
        /// Ответ ленты на следующий запрос
        /// </summary>
        private string? _ranking;

        /// <summary>
        /// Признак недоступности рейтинга
        /// </summary>
        public bool RankingUnavailable { get; set; }

        /// <summary>
        /// Признак недоступности материалов
        /// </summary>
        public bool MaterialsUnavailable { get; set; }

        /// <summary>
        /// Меняет дату и просмотры в сокращённой записи
        /// </summary>
        public void SetRanking(string day, long pageId, long views)
        {
            var article = _entry.DeepClone();
            article["pageid"] = pageId;
            article["views"] = views;
            _ranking = RankingJson(day, article);
        }

        /// <inheritdoc/>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath.StartsWith("/api/rest_v1/feed/featured/", StringComparison.Ordinal))
                return RankingUnavailable ? new(HttpStatusCode.Forbidden) : Json(_ranking ?? RankingJson("2026-12-08Z", _entry.DeepClone()));

            if (MaterialsUnavailable)
                return new(HttpStatusCode.Forbidden);

            if (request.RequestUri.Query.Contains("prop=imageinfo", StringComparison.Ordinal))
            {
                var files = JsonNode.Parse(WikipediaTopicSourceTests.Fixture("imageinfo"))!;
                files["query"]!["pages"]!.AsArray().RemoveAt(0);
                return Json(files.ToJsonString());
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50), cancellationToken);
            return Json(WikipediaTopicSourceTests.Fixture("article"));
        }

        /// <summary>
        /// Ограничивает записанный рейтинг одной позицией
        /// </summary>
        private static string RankingJson(string day, JsonNode article) =>
            new JsonObject { ["mostread"] = new JsonObject { ["date"] = day, ["articles"] = new JsonArray(article) } }.ToJsonString();

        /// <summary>
        /// Возвращает запись как ответ MediaWiki
        /// </summary>
        private static HttpResponseMessage Json(string content) => new(HttpStatusCode.OK) { Content = new StringContent(content) };
    }
}
