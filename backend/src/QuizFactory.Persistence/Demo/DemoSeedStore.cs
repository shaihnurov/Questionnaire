using System.Data;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Persistence.Context;
using QuizFactory.Persistence.Repositories;

namespace QuizFactory.Persistence.Demo;

/// <summary>
/// Экспортирует и загружает демонстрационную тему
/// </summary>
public sealed class DemoSeedStore(QuizFactoryDbContext db)
{
    /// <summary>
    /// Путь к файлу относительно каталога backend или каталога приложения
    /// </summary>
    public static string RelativePath { get; } = Path.Combine("seed", "demo-topic.json");

    /// <summary>
    /// Заголовок проверенной темы
    /// </summary>
    private const string TopicTitle = "The Game Awards 2026";

    /// <summary>
    /// Условия использования сохранённых фрагментов Wikipedia
    /// </summary>
    private const string Attribution = "Text from Wikipedia by its contributors (see the source article and its history), licensed under CC BY-SA 4.0 " +
        "(https://creativecommons.org/licenses/by-sa/4.0/). The snapshot contains excerpts. Image attribution and licenses are listed per file.";

    /// <summary>
    /// Настройки читаемого формата файла
    /// </summary>
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>
    /// Экспортирует один полный набор викторин из согласованного снимка базы
    /// </summary>
    public async Task ExportAsync(string path, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var topics = await db.Set<Topic>().AsNoTracking().Where(topic => topic.Title == TopicTitle).Take(2).ToArrayAsync(cancellationToken);
        if (topics.Length != 1)
            throw new InvalidOperationException($"Expected one topic titled '{TopicTitle}', found {(topics.Length == 0 ? "none" : "more than one")}.");
        var topic = topics[0];
        var quizzes = await db.Set<Quiz>().AsNoTracking().Where(quiz => quiz.TopicId == topic.Id).OrderBy(quiz => quiz.Kind).ToArrayAsync(cancellationToken);
        var kinds = Enum.GetValues<QuizKind>();
        var batches = quizzes.GroupBy(quiz => (quiz.GenerationJobId, quiz.SourceSnapshotId))
            .Where(batch => batch.Select(quiz => quiz.Kind).SequenceEqual(kinds)).Take(2).ToArray();
        if (batches.Length != 1)
            throw new InvalidOperationException($"Expected one complete set of five quizzes for '{TopicTitle}', found {(batches.Length == 0 ? "none" : "more than one")}.");
        var batch = batches[0];
        var snapshot = await db.Set<SourceSnapshot>().AsNoTracking().SingleAsync(
            source => source.TopicId == topic.Id && source.Id == batch.Key.SourceSnapshotId, cancellationToken);
        var seed = DemoSeed.From(Attribution, topic, snapshot, batch);
        await transaction.CommitAsync(cancellationToken);

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(seed, JsonOptions), cancellationToken);
    }

    /// <summary>
    /// Одной транзакцией добавляет демонстрационную тему, если она ещё отсутствует
    /// </summary>
    public async Task ImportAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
            return;

        await using var file = File.OpenRead(path);
        var seed = await JsonSerializer.DeserializeAsync<DemoSeed>(file, JsonOptions, cancellationToken)
            ?? throw new InvalidDataException("The demo seed file is empty.");
        var pageId = seed.Topic.WikipediaPageId;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({TopicRepository.TopicWriteLock})", cancellationToken);
        if (await db.Set<Topic>().AnyAsync(topic => topic.Id == seed.Topic.Id || (pageId.HasValue && topic.WikipediaPageId == pageId), cancellationToken))
            return;

        var (topic, quizzes) = seed.Restore();
        db.Add(topic);
        db.AddRange(quizzes);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
