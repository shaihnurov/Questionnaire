using Microsoft.EntityFrameworkCore;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Application.Features.Topics;
using QuizFactory.Domain.Entities;
using QuizFactory.Persistence.Context;

namespace QuizFactory.Persistence.Repositories;

/// <summary>
/// Репозиторий тем в PostgreSQL
/// </summary>
internal sealed class TopicRepository(QuizFactoryDbContext db) : ITopicRepository
{
    /// <summary>
    /// Ключ транзакционной блокировки вставки тем из рейтинга и демофайла
    /// </summary>
    internal const long TopicWriteLock = 0x51555A46544F5049L;

    /// <inheritdoc/>
    public Task<Topic?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<Topic>().Include(topic => topic.Snapshots).SingleOrDefaultAsync(topic => topic.Id == id, cancellationToken);

    /// <inheritdoc/>
    public Task<SourceSnapshot?> GetSnapshotAsync(Guid topicId, Guid snapshotId, CancellationToken cancellationToken) =>
        db.Set<SourceSnapshot>().AsNoTracking().SingleOrDefaultAsync(snapshot => snapshot.TopicId == topicId && snapshot.Id == snapshotId, cancellationToken);

    /// <inheritdoc/>
    public void Add(Topic topic) => db.Add(topic);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<TopicSummaryDto>> ListAsync(CancellationToken cancellationToken)
    {
        var topics = await db.Set<Topic>().AsNoTracking().Where(item => item.IsDemo || item.IsTrending)
            .OrderBy(item => item.IsDemo).ThenBy(item => item.Rank).ThenBy(item => item.Id)
            .Select(item => new { item.Id, item.Title, item.IsDemo, item.Rank, item.RankingDay, item.SourceUrl, item.Summary, item.ViewHistory })
            .ToListAsync(cancellationToken);

        return [.. topics.Select(item => new TopicSummaryDto(item.Id, item.Title, item.IsDemo ? "Demo" : "Wikipedia", item.SourceUrl,
            item.Summary, item.IsDemo, item.IsDemo ? null : item.Rank, item.ViewHistory.FirstOrDefault(view => view.Day == item.RankingDay)?.Views,
            item.IsDemo ? [] : item.ViewHistory))];
    }

    /// <inheritdoc/>
    public async Task PublishRankingAsync(TopicRanking ranking, CancellationToken cancellationToken)
    {
        var pageIds = ranking.Topics.Select(item => item.PageId).ToArray();
        for (var attempt = 0; ; attempt++)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({TopicWriteLock})", cancellationToken);

            var topics = await db.Set<Topic>().Where(item => item.IsTrending || (item.WikipediaPageId.HasValue && pageIds.Contains(item.WikipediaPageId.Value))).ToListAsync(cancellationToken);

            if (topics.Any(item => item.IsTrending && item.RankingDay > ranking.Day))
                return;

            var byPageId = topics.Where(item => item.WikipediaPageId.HasValue).ToDictionary(item => item.WikipediaPageId!.Value);
            foreach (var topic in topics.Where(item => item.IsTrending && !pageIds.Contains(item.WikipediaPageId!.Value)))
                topic.LeaveRanking();

            foreach (var article in ranking.Topics)
            {
                if (!byPageId.TryGetValue(article.PageId, out var topic))
                {
                    topic = new Topic(article.Title, article.Rank);
                    Add(topic);
                }

                topic.PublishRanking(ranking.Day, article);
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt < 2)
            {
                await transaction.RollbackAsync(cancellationToken);
                db.ChangeTracker.Clear();
            }
        }
    }

    /// <inheritdoc/>
    public async Task<SourceSnapshot> SaveFirstSnapshotAsync(Topic topic, TopicMaterials materials, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            if (topic.Snapshots.FirstOrDefault() is { } existing)
                return existing;

            var snapshot = topic.AddSnapshot(materials.Url, materials.RetrievedAt, materials.Fragments, materials.Images);
            db.Add(snapshot);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return snapshot;
            }
            catch (DbUpdateConcurrencyException) when (attempt < 2)
            {
                db.ChangeTracker.Clear();
                topic = await GetAsync(topic.Id, cancellationToken) ?? throw new InvalidOperationException("Topic disappeared while saving its snapshot.");
            }
        }
    }
}
