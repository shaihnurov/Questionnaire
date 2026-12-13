using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Exceptions;
using QuizFactory.Application.Features.Topics;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.ValueObjects;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace QuizFactory.Infrastructure.Topics;

/// <summary>
/// Читает рейтинг Wikifeeds и материалы статей MediaWiki
/// </summary>
public sealed partial class WikipediaTopicSource(HttpClient client, TimeProvider clock) : ITopicSource
{
    /// <summary>
    /// Общие параметры запросов к MediaWiki
    /// </summary>
    private const string ActionApi = "w/api.php?action=query&format=json&formatversion=2";

    /// <summary>
    /// Допустимые значения лицензий из метаданных файлов
    /// </summary>
    private static readonly HashSet<string> FreeLicenses = new(StringComparer.OrdinalIgnoreCase)
    {
        "cc0", "cc0-1.0", "cc-zero", "pd", "public domain", "pdm", "pdm-1.0",
        "Public domain mark", "Public Domain Mark 1.0", "cc0 1.0"
    };

    /// <inheritdoc/>
    public Task<TopicRanking> GetRankingAsync(CancellationToken cancellationToken) =>
        WithDeadlineAsync(LoadRankingAsync, TimeSpan.FromSeconds(30), cancellationToken);

    /// <inheritdoc/>
    public Task<TopicMaterials> GetMaterialsAsync(long pageId, CancellationToken cancellationToken) =>
        WithDeadlineAsync(token => LoadMaterialsAsync(pageId, token), TimeSpan.FromSeconds(90), cancellationToken);

    /// <summary>
    /// Ищет ближайший непустой рейтинг
    /// </summary>
    private async Task<TopicRanking> LoadRankingAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        for (var offset = 0; offset <= 3; offset++)
        {
            var date = today.AddDays(-offset).ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            var feed = await ReadJsonAsync($"api/rest_v1/feed/featured/{date}", cancellationToken, allowNotFound: true);
            var mostRead = Property(feed, "mostread");
            var articles = Values(Property(mostRead, "articles")).ToArray();

            if (articles.Length == 0)
                continue;

            if (!TryReadDay(String(mostRead, "date"), out var day))
                throw new TopicSourceException("Wikipedia did not specify the ranking date.");

            var ranked = articles.Select(ReadArticle).OfType<RankedTopic>().OrderBy(item => item.Rank).DistinctBy(item => item.PageId).Take(20).ToArray();

            if (ranked.Length > 0)
                return new TopicRanking(day, ranked);
        }

        throw new TopicSourceException("No ranking is available in the Wikipedia feed.");
    }

    /// <summary>
    /// Читает статью главного пространства имён с её историей
    /// </summary>
    private static RankedTopic? ReadArticle(JsonElement article)
    {
        var title = String(Property(article, "titles"), "normalized") ?? String(article, "normalizedtitle") ?? String(article, "title")?.Replace('_', ' ');

        if (string.IsNullOrWhiteSpace(title) || title.Equals("Main Page", StringComparison.OrdinalIgnoreCase) ||
            title.StartsWith("Deaths in ", StringComparison.OrdinalIgnoreCase) || title.StartsWith("List of ", StringComparison.OrdinalIgnoreCase) ||
            Number(Property(article, "namespace"), "id") != 0 ||
            Number(article, "pageid") is not > 0 || Number(article, "rank") is not (> 0 and <= int.MaxValue) || Number(article, "views") is not >= 0)
            return null;

        var pageId = Number(article, "pageid")!.Value;
        var rank = (int)Number(article, "rank")!.Value;
        var views = Number(article, "views")!.Value;
        var history = new List<DailyViews>();

        foreach (var observation in Values(Property(article, "view_history")))
        {
            if (TryReadDay(String(observation, "date"), out var day) && Number(observation, "views") is >= 0 and var count)
                history.Add(new DailyViews(day, null, count));
        }

        var rawUrl = String(Property(Property(article, "content_urls"), "desktop"), "page");
        var url = HttpsUrl(rawUrl);

        if (url?.Host != "en.wikipedia.org")
            url = new Uri(FormattableString.Invariant($"https://en.wikipedia.org/?curid={pageId}"));

        return new RankedTopic(pageId, title, url, String(article, "extract") ?? String(article, "description"), rank, views, history);
    }

    /// <summary>
    /// Загружает полный текст и файл-страницы с учётом продолжения
    /// </summary>
    private async Task<TopicMaterials> LoadMaterialsAsync(long pageId, CancellationToken cancellationToken)
    {
        var request = FormattableString.Invariant($"{ActionApi}&pageids={pageId}&redirects=1&prop=extracts%7Cinfo%7Cimages&imlimit=100");

        var titles = new HashSet<string>(StringComparer.Ordinal);
        string? extract = null;
        long? revision = null;
        var continuation = "";

        do
        {
            var response = await ReadJsonAsync(request + continuation, cancellationToken);
            var page = Values(Property(Property(response, "query"), "pages")).FirstOrDefault();
            extract ??= String(page, "extract");
            revision ??= Number(page, "lastrevid");
            foreach (var image in Values(Property(page, "images")))
            {
                if (String(image, "title") is { } title)
                    titles.Add(title);
            }

            continuation = ReadContinuation(response);
        }
        while (continuation.Length > 0);

        if (string.IsNullOrWhiteSpace(extract) || revision is not > 0)
            throw new TopicSourceException("Wikipedia did not return the full article.");

        var fragments = ReadProse(extract).Select((item, index) => new SourceFragment(Guid.NewGuid(), index + 1, item)).ToArray();
        var images = await LoadImagesAsync(titles, cancellationToken);
        var url = new Uri(FormattableString.Invariant($"https://en.wikipedia.org/wiki/Special:PermanentLink/{revision}"));

        return new TopicMaterials(url, clock.GetUtcNow(), fragments, images);
    }

    /// <summary>
    /// Извлекает абзацы, пропуская заголовки и служебные разделы со всеми подразделами
    /// </summary>
    private static IEnumerable<string> ReadProse(string extract)
    {
        string[] excluded = ["Notes", "References", "External links", "See also", "Further reading"];
        var skippedContainers = 0;
        var excludedLevel = int.MaxValue;

        foreach (Match element in ProseElement().Matches(extract))
        {
            if (element.Groups["container"].Success)
            {
                skippedContainers = element.Groups["close"].Success ? Math.Max(0, skippedContainers - 1) : skippedContainers + 1;
                continue;
            }

            if (skippedContainers > 0 || !element.Groups["block"].Success)
                continue;

            var tag = element.Groups["block"].Value;
            var text = PlainText(element.Groups["text"].Value);

            if (tag.Length == 2)
            {
                var level = tag[1] - '0';
                if (level <= excludedLevel)
                    excludedLevel = excluded.Contains(text, StringComparer.OrdinalIgnoreCase) ? level : int.MaxValue;
            }
            else if (excludedLevel == int.MaxValue && text.Length >= 60 && !text.EndsWith(':'))
                yield return text;
        }
    }

    /// <summary>
    /// Проверяет лицензию и атрибуцию каждого файла
    /// </summary>
    private async Task<IReadOnlyList<SourceImage>> LoadImagesAsync(IEnumerable<string> titles, CancellationToken cancellationToken)
    {
        var images = new Dictionary<Uri, SourceImage>();
        foreach (var batch in titles.Chunk(5))
        {
            var encoded = Uri.EscapeDataString(string.Join('|', batch));
            var request = $"{ActionApi}&titles={encoded}&redirects=1&prop=imageinfo&iilimit=1&iiprop=url%7Cmime%7Csize%7Cextmetadata" +
                "&iiextmetadatafilter=ImageDescription%7CArtist%7CAttribution%7CLicense%7CLicenseShortName%7CLicenseUrl%7CNonFree";
            var continuation = "";

            do
            {
                var response = await ReadJsonAsync(request + continuation, cancellationToken);
                var pages = Values(Property(Property(response, "query"), "pages"));
                foreach (var page in pages)
                {
                    if (String(page, "title") is not { } title || ExcludedTitle().IsMatch(title))
                        continue;
                    if (ReadImage(Values(Property(page, "imageinfo")).FirstOrDefault()) is { } image)
                        images.TryAdd(image.FilePage, image);
                }

                continuation = ReadContinuation(response);
            }
            while (continuation.Length > 0);
        }

        return [.. images.Values];
    }

    /// <summary>
    /// Отбирает изображения с подтверждённой свободной лицензией и атрибуцией
    /// </summary>
    private static SourceImage? ReadImage(JsonElement image)
    {
        var metadata = Property(image, "extmetadata");
        var nonFree = Property(Property(metadata, "NonFree"), "value");
        var license = Metadata(metadata, "License")?.Trim();
        var shortName = Metadata(metadata, "LicenseShortName")?.Trim();
        var author = PlainText(Metadata(metadata, "Attribution") ?? "");

        if (author.Length == 0)
            author = PlainText(Metadata(metadata, "Artist") ?? "");

        var url = HttpsUrl(String(image, "url"));
        var filePage = HttpsUrl(String(image, "descriptionurl"));
        if (nonFree.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null or JsonValueKind.False) &&
            (nonFree.ValueKind != JsonValueKind.String || nonFree.GetString()?.ToLowerInvariant() is not ("" or "false" or "0")))
            return null;

        var description = PlainText(Metadata(metadata, "ImageDescription") ?? "");

        if (description.Length == 0 || Number(image, "width") is not >= 400 || String(image, "mime") is not ("image/jpeg" or "image/png" or "image/webp"))
            return null;
        if (!IsFreeLicense(license ?? shortName) || (!string.IsNullOrEmpty(shortName) && !IsFreeLicense(shortName)) || url is null || filePage is null || author.Length == 0)
            return null;

        return new SourceImage(Guid.NewGuid(), url, author, string.IsNullOrWhiteSpace(shortName) ? license! : shortName, filePage, description);
    }

    /// <summary>
    /// Проверяет идентификаторы разрешённых лицензий Creative Commons и public domain
    /// </summary>
    private static bool IsFreeLicense(string? license) => license is not null && (FreeLicenses.Contains(license) || FreeCreativeCommons().IsMatch(license));

    /// <summary>
    /// Читает JSON, повторяя временные ошибки HTTP и сети
    /// </summary>
    private async Task<JsonElement> ReadJsonAsync(string path, CancellationToken cancellationToken, bool allowNotFound = false)
    {
        if (client.DefaultRequestHeaders.UserAgent.Count == 0)
            throw new TopicSourceException("Configure Wikipedia__UserAgent to access Wikipedia.");

        for (var attempt = 0; ; attempt++)
        {
            TimeSpan delay;
            using (var attemptTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                attemptTimeout.CancelAfter(TimeSpan.FromSeconds(8));
                try
                {
                    using var response = await client.GetAsync(path, HttpCompletionOption.ResponseHeadersRead, attemptTimeout.Token);
                    if (allowNotFound && response.StatusCode == HttpStatusCode.NotFound)
                        return default;

                    if (response.IsSuccessStatusCode)
                    {
                        using var data = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(attemptTimeout.Token),
                            cancellationToken: attemptTimeout.Token);
                        if (data.RootElement.ValueKind != JsonValueKind.Object || Property(data.RootElement, "error").ValueKind != JsonValueKind.Undefined)
                            throw new TopicSourceException("Wikipedia returned an API error.");

                        return data.RootElement.Clone();
                    }

                    if (attempt == 2 || (response.StatusCode != HttpStatusCode.TooManyRequests && (int)response.StatusCode < 500))
                        throw new TopicSourceException($"Wikipedia returned HTTP {(int)response.StatusCode}.");

                    delay = RetryDelay(response.Headers.RetryAfter, attempt);
                }
                catch (Exception exception) when (exception is HttpRequestException or IOException ||
                    exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
                {
                    if (attempt == 2)
                        throw new TopicSourceException("The Wikipedia request failed.", exception);

                    delay = RetryDelay(null, attempt);
                }
                catch (JsonException exception)
                {
                    throw new TopicSourceException("Wikipedia returned invalid JSON.", exception);
                }
            }

            await Task.Delay(delay, clock, cancellationToken);
        }
    }

    /// <summary>
    /// Учитывает задержку сервера и ограничивает ожидание общим дедлайном
    /// </summary>
    private TimeSpan RetryDelay(RetryConditionHeaderValue? header, int attempt)
    {
        var delay = header?.Delta ?? (header?.Date is { } date ? date - clock.GetUtcNow() : TimeSpan.FromMilliseconds(250 * (attempt + 1)));
        return TimeSpan.FromSeconds(Math.Clamp(delay.TotalSeconds, 0, 90));
    }

    /// <summary>
    /// Прерывает всю операцию по истечении времени
    /// </summary>
    private static async Task<T> WithDeadlineAsync<T>(Func<CancellationToken, Task<T>> load, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            return await load(deadline.Token);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TopicSourceException("The Wikipedia request timed out.", exception);
        }
    }

    /// <summary>
    /// Кодирует все параметры продолжения MediaWiki
    /// </summary>
    private static string ReadContinuation(JsonElement response)
    {
        var continuation = Property(response, "continue");
        return continuation.ValueKind == JsonValueKind.Object
            ? string.Concat(continuation.EnumerateObject().Select(item => "&" + Uri.EscapeDataString(item.Name) + "=" + Uri.EscapeDataString(item.Value.ToString()))) : "";
    }

    /// <summary>
    /// Выбирает свойство JSON, когда оно существует
    /// </summary>
    private static JsonElement Property(JsonElement data, string name) =>
        data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out var value) ? value : default;

    /// <summary>
    /// Читает массив или возвращает пустую последовательность
    /// </summary>
    private static JsonElement.ArrayEnumerator Values(JsonElement data) => data.ValueKind == JsonValueKind.Array ? data.EnumerateArray() : default;

    /// <summary>
    /// Читает строковое свойство JSON
    /// </summary>
    private static string? String(JsonElement data, string name) => Property(data, name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

    /// <summary>
    /// Читает целое свойство JSON
    /// </summary>
    private static long? Number(JsonElement data, string name) =>
        Property(data, name) is { ValueKind: JsonValueKind.Number } value && value.TryGetInt64(out var number) ? number : null;

    /// <summary>
    /// Читает строковое значение поля атрибуции
    /// </summary>
    private static string? Metadata(JsonElement data, string name) => String(Property(data, name), "value");

    /// <summary>
    /// Читает календарную дату из формата ленты
    /// </summary>
    private static bool TryReadDay(string? value, out DateOnly day) =>
        DateOnly.TryParseExact(value?.TrimEnd('Z'), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day);

    /// <summary>
    /// Проверяет адрес, полученный из ответа источника
    /// </summary>
    private static Uri? HttpsUrl(string? value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" ? uri : null;

    /// <summary>
    /// Преобразует атрибуцию с HTML-разметкой в обычный текст
    /// </summary>
    private static string PlainText(string html) => WebUtility.HtmlDecode(HtmlTag().Replace(html, "")).Trim();

    /// <summary>
    /// Распознаёт абзацы, заголовки и границы списков и таблиц в HTML-выдаче TextExtracts
    /// </summary>
    [GeneratedRegex(@"<!--.*?-->|<(?<close>/)?(?<container>table|ul|ol|dl)(?=[\s>])[^>]*>|<(?<block>(?<paragraph>p)|h(?<level>[1-6]))(?=[\s>])[^>]*>(?<text>.*?)</(?(paragraph)p|h(?-i:\k<level>))\s*>",
        RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ProseElement();

    /// <summary>
    /// Распознаёт идентификаторы свободных лицензий Creative Commons
    /// </summary>
    [GeneratedRegex(@"^(?:CC[ -]BY(?:[ -]SA)?(?:[ -](?:1\.0|2\.0|2\.5|3\.0|4\.0)(?:[ -][A-Z]{2,3})?)?|(?:PD|Public domain)[ -](?:[A-Z]{2,3}|USGov|old)(?:-[a-z0-9]+)*)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FreeCreativeCommons();

    /// <summary>
    /// Отсекает служебную графику по отдельным словам в имени файла
    /// </summary>
    [GeneratedRegex(@"(?:^|[^a-z])(?:logo|flag|icon|map|protection|protected|maintenance|padlock|ambox|stub|lock|pp)(?:[^a-z]|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExcludedTitle();

    /// <summary>
    /// Находит теги разметки в строке атрибуции
    /// </summary>
    [GeneratedRegex(@"<[^>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex HtmlTag();
}