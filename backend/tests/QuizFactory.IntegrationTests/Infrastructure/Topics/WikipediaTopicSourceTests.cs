using QuizFactory.Application.Exceptions;
using QuizFactory.Application.Features.Topics;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.ValueObjects;
using QuizFactory.Infrastructure.Topics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace QuizFactory.IntegrationTests.Infrastructure.Topics;

/// <summary>
/// Проверяет протокол Wikifeeds и MediaWiki на записях ответов
/// </summary>
public sealed class WikipediaTopicSourceTests
{
    /// <summary>
    /// Проверяет каждое ограничение независимо на одном файле
    /// </summary>
    [Theory]
    [InlineData("mime", "image/png", true)]
    [InlineData("mime", "image/webp", true)]
    [InlineData("mime", "image/svg+xml", false)]
    [InlineData("mime", "image/gif", false)]
    [InlineData("width", "399", false)]
    [InlineData("width", "400", true)]
    [InlineData("title", "File:Team_logo.png", false)]
    [InlineData("title", "File:Flag of France.jpg", false)]
    [InlineData("title", "File:Film-icon.jpg", false)]
    [InlineData("title", "File:World Map.jpg", false)]
    [InlineData("title", "File:Semi-protection-shackle.png", false)]
    [InlineData("title", "File:Ambox warning.png", false)]
    [InlineData("title", "File:Maintenance.png", false)]
    [InlineData("title", "File:Maple tree.jpg", true)]
    [InlineData("ImageDescription", "<b>Earth <i>&amp; Moon</i></b>", true)]
    [InlineData("ImageDescription", null, false)]
    [InlineData("ImageDescription", "<i> </i>", false)]
    [InlineData("Artist", null, false)]
    [InlineData("NonFree", "true", false)]
    [InlineData("LicenseShortName", "Fair use", false)]
    [InlineData("License", "unknown", false)]
    [InlineData("License", "CC BY-NC 4.0", false)]
    [InlineData("License", "cc-by-4.0", true)]
    [InlineData("License", "CC BY-SA 3.0 DE", true)]
    [InlineData("License", "CC0", true)]
    [InlineData("License", "PD-US-expired", true)]
    [InlineData("License", "Public domain UK", true)]
    public async Task FiltersImageMetadata(string field, string? value, bool expected)
    {
        var response = JsonNode.Parse(Fixture("imageinfo"))!;
        var page = response["query"]!["pages"]![0]!;
        var image = page["imageinfo"]![0]!;
        var metadata = image["extmetadata"]!;
        if (field == "title")
            page[field] = value;
        else if (field == "width")
            image[field] = int.Parse(value!);
        else if (field == "mime")
            image[field] = value;
        else
        {
            if (field == "License")
                metadata.AsObject().Remove("LicenseShortName");
            metadata[field] = new JsonObject { ["value"] = value };
        }

        using var transport = new ScriptedTransport(Json(Fixture("article")), Json(response.ToJsonString()));
        using var client = Client(transport);
        var materials = await new WikipediaTopicSource(client, new FixedClock()).GetMaterialsAsync(84163385, CancellationToken.None);
        Assert.Equal(expected, materials.Images.Any());
        if (field == "ImageDescription" && expected)
            Assert.Equal("Earth & Moon", Assert.Single(materials.Images).Description);
    }

    /// <summary>
    /// Проверяет откат по дате, фильтрацию, дедупликацию и лимит
    /// </summary>
    [Fact]
    public async Task FallsBackAndReturnsTopTwentyArticles()
    {
        var feed = JsonNode.Parse(Fixture("featured"))!;
        var articles = feed["mostread"]!["articles"]!.AsArray();
        var top = articles[0]!;
        var duplicate = top.DeepClone();
        var mainPage = top.DeepClone();
        mainPage["titles"]!["normalized"] = "Main Page";
        mainPage["pageid"] = 1;
        var servicePage = top.DeepClone();
        servicePage["namespace"]!["id"] = 4;
        servicePage["pageid"] = 2;
        articles.Insert(0, duplicate);
        articles.Insert(0, mainPage);
        articles.Insert(0, servicePage);

        using var transport = new ScriptedTransport(
            Json(Fixture("featured-without-mostread")),
            Json(feed.ToJsonString()));
        using var client = Client(transport);

        var ranking = await new WikipediaTopicSource(client, new FixedClock()).GetRankingAsync(CancellationToken.None);

        Assert.Equal(new DateOnly(2026, 12, 8), ranking.Day);
        Assert.Equal(20, ranking.Topics.Count);
        Assert.DoesNotContain(ranking.Topics, item => item.Title.StartsWith("List of ") || item.Title.StartsWith("Deaths in "));
        Assert.Equal(2139900, ranking.Topics[0].PageId);
        Assert.Equal(329428, ranking.Topics[0].Views);
        Assert.All(ranking.Topics.SelectMany(item => item.History), item => Assert.Null(item.Rank));
        Assert.DoesNotContain(ranking.Topics, item => item.PageId is 1 or 2);
        Assert.Equal(20, ranking.Topics.Select(item => item.PageId).Distinct().Count());
        Assert.Equal(["/api/rest_v1/feed/featured/2026/12/10", "/api/rest_v1/feed/featured/2026/12/09"], transport.Paths);
    }

    /// <summary>
    /// Продолжает запрос материалов и пропускает постер fair use
    /// </summary>
    [Fact]
    public async Task KeepsOnlyFreeImagesAndNumbersFragments()
    {
        var response = JsonNode.Parse(Fixture("article"))!;
        var article = response["query"]!["pages"]![0]!;
        article["extract"] = article["extract"]!.GetValue<string>() + "<p>Тестовая граница абзаца с достаточной длиной для включения в снимок.</p>";
        response["continue"] = new JsonObject { ["continue"] = "||", ["imcontinue"] = "84163385|File:Next.jpg" };
        const string next = """{"batchcomplete":true,"query":{"pages":[{"images":[{"title":"File:Earth Eastern Hemisphere.jpg"}]}]}}""";
        using var transport = new ScriptedTransport(Json(response.ToJsonString()), Json(next), Json(Fixture("imageinfo")));
        using var client = Client(transport);

        var materials = await new WikipediaTopicSource(client, new FixedClock()).GetMaterialsAsync(84163385, CancellationToken.None);

        Assert.Equal([1, 2], materials.Fragments.Select(item => item.Number));
        Assert.Equal($"https://en.wikipedia.org/wiki/Special:PermanentLink/{article["lastrevid"]}", materials.Url.AbsoluteUri);
        var image = Assert.Single(materials.Images);
        Assert.Equal("NASA", image.Author);
        Assert.Equal("Earth Eastern Hemisphere", image.Description);
        Assert.Contains("ImageDescription", transport.Paths[2]);
        Assert.Contains("size", transport.Paths[2]);
        Assert.Equal("Public domain", image.License);
        Assert.Equal("commons.wikimedia.org", image.FilePage.Host);
        Assert.DoesNotContain("explaintext", transport.Paths[0]);
        Assert.Contains("continue=%7C%7C", transport.Paths[1]);
        Assert.Contains("imcontinue=84163385%7CFile%3ANext.jpg", transport.Paths[1]);
        Assert.Contains("titles=File%3AYou%20Can%20See%20Everything%20poster.jpeg%7CFile%3AEarth%20Eastern%20Hemisphere.jpg", transport.Paths[2]);
    }

    /// <summary>
    /// Сохраняет только очищенные абзацы и учитывает их длину при проверке доступности
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SavesAndDisplaysOnlyCleanProse(bool withProse)
    {
        var response = JsonNode.Parse(Fixture("article"))!;
        var article = response["query"]!["pages"]![0]!;
        article.AsObject().Remove("images");
        var minimum = new string('a', 60);
        const string body = "The main text contains an ampersand & enough characters to qualify as prose.";
        const string omitted = "This paragraph contains enough characters to qualify if its context is ignored.";
        article["extract"] = $"""
            {(withProse ? $"<p>{minimum}</p>" : "")}
            <p>{new string('b', 59)}</p>
            <p>These are the names of all people involved in the documentary film:</p>
            <h2>This empty section has a heading of at least sixty characters</h2>
            <h2><span>Notes</span></h2><p>{omitted}</p>
            <h3>Subsection of notes</h3><p>{omitted}</p>
            <h2>References</h2><p>{omitted}</p>
            <h2>External links</h2><p>{omitted}</p>
            <h2>See also</h2><p>{omitted}</p>
            <h2>Further reading</h2><p>{omitted}</p>
            <h2>Background</h2>
            <ul><li><ol><li><p>{omitted}</p></li></ol><p>{omitted}</p></li></ul>
            <table><tr><td><p>{omitted}</p></td></tr></table>
            {(withProse ? $"<p>{body.Replace("&", "<b>&amp;</b>")}</p>" : "")}
            """;
        using var transport = new ScriptedTransport(Json(response.ToJsonString()));
        using var client = Client(transport);
        var materials = await new WikipediaTopicSource(client, new FixedClock()).GetMaterialsAsync(84163385, CancellationToken.None);
        var snapshot = new Topic("Test topic", 84163385).AddSnapshot(materials.Url, materials.RetrievedAt, materials.Fragments, materials.Images);
        var displayed = TopicSnapshotDto.From(snapshot);

        string[] expected = withProse ? [minimum, body] : [];
        Assert.Equal(expected, displayed.Fragments.Select(fragment => fragment.Text));
        Assert.Equal(Enumerable.Range(1, expected.Length), displayed.Fragments.Select(fragment => fragment.Number));
        var length = expected.Sum(text => text.Length);
        Assert.Equal($"Not enough freely licensed images: 0 of 4. Not enough text: {length} of 8000 characters.",
            new GenerationRequirements().GetIneligibilityReason(snapshot));
    }

    /// <summary>
    /// Повторяет временный отказ на той же дате с учётом Retry-After
    /// </summary>
    [Fact]
    public async Task RetriesThrottledRequest()
    {
        var throttled = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        throttled.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.Zero);
        using var transport = new ScriptedTransport(throttled, Json(Fixture("featured")));
        using var client = Client(transport);

        Assert.NotEmpty((await new WikipediaTopicSource(client, new FixedClock()).GetRankingAsync(CancellationToken.None)).Topics);
        Assert.Equal(2, transport.Paths.Count);
        Assert.Equal(transport.Paths[0], transport.Paths[1]);
    }

    /// <summary>
    /// Возвращает ошибку источника после третьей неудачной попытки
    /// </summary>
    [Fact]
    public async Task StopsAfterThreeServerErrors()
    {
        using var transport = new ScriptedTransport(new(HttpStatusCode.ServiceUnavailable), new(HttpStatusCode.BadGateway), new(HttpStatusCode.GatewayTimeout));
        using var client = Client(transport);

        await Assert.ThrowsAsync<TopicSourceException>(() => new WikipediaTopicSource(client, new FixedClock()).GetRankingAsync(CancellationToken.None));
        Assert.Equal(3, transport.Paths.Count);
    }

    /// <summary>
    /// Создаёт ответ из записи JSON
    /// </summary>
    private static HttpResponseMessage Json(string content) => new(HttpStatusCode.OK) { Content = new StringContent(content, Encoding.UTF8, "application/json") };

    /// <summary>
    /// Читает сокращённую запись ответа
    /// </summary>
    internal static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Infrastructure", "Topics", "Fixtures", name + ".json"));

    /// <summary>
    /// Создаёт клиент с тестовым транспортом
    /// </summary>
    private static HttpClient Client(ScriptedTransport transport)
    {
        var client = new HttpClient(transport, disposeHandler: false) { BaseAddress = new Uri("https://en.wikipedia.org/") };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("QuestionnaireFactoryTests/1.0 (https://example.org/contact)");
        return client;
    }

    /// <summary>
    /// Фиксирует дату ленты
    /// </summary>
    private sealed class FixedClock : TimeProvider
    {
        /// <inheritdoc/>
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 10, 0, 0, 0, TimeSpan.Zero);
    }

    /// <summary>
    /// Возвращает записанные ответы вместо сетевых запросов
    /// </summary>
    private sealed class ScriptedTransport(params HttpResponseMessage[] responses) : HttpMessageHandler
    {
        /// <summary>
        /// Порядок отправленных запросов
        /// </summary>
        public List<string> Paths { get; } = [];

        /// <inheritdoc/>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Paths.Add(request.RequestUri!.PathAndQuery);
            return Task.FromResult(responses[Paths.Count - 1]);
        }
    }
}
