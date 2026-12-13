using Microsoft.EntityFrameworkCore;
using Npgsql;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Application.Features.Adaptation;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;
using QuizFactory.Persistence.Context;

namespace QuizFactory.Persistence.Repositories;

/// <summary>
/// Репозиторий адаптации игроков в PostgreSQL
/// </summary>
internal sealed class PlayerAdaptationRepository(QuizFactoryDbContext db) : IPlayerAdaptationRepository
{
    /// <summary>
    /// Максимальное число событий в ответе API
    /// </summary>
    private const int RecentEventLimit = 50;

    /// <summary>
    /// Загружает состояние и журнал игрока
    /// </summary>
    public Task<PlayerAdaptation?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<PlayerAdaptation>().SingleOrDefaultAsync(adaptation => adaptation.Id == id, cancellationToken);

    /// <inheritdoc/>
    public Task<int?> GetStartingDifficultyAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<PlayerAdaptation>().AsNoTracking().Where(item => item.Id == id).Select(item => (int?)item.StartingDifficulty)
            .SingleOrDefaultAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<AdaptationDto?> GetSummaryAsync(Guid id, CancellationToken cancellationToken)
    {
        var summary = await db.Set<PlayerAdaptation>().AsNoTracking().Where(item => item.Id == id)
            .Select(item => new
            {
                item.StartingDifficulty,
                Events = item.Events.OrderByDescending(entry => entry.OccurredAt).ThenByDescending(entry => entry.Id).Take(RecentEventLimit)
                    .Select(entry => new AdaptationEventDto(entry.Id, entry.OccurredAt, entry.Signal.ToString(), entry.AttemptId, entry.QuizKind.ToString(),
                        entry.TopicTitle, entry.ScorePercent, (int)entry.OldValue, (int)entry.NewValue, entry.Reason)).ToArray()
            }).SingleOrDefaultAsync(cancellationToken);

        return summary is null ? null : new AdaptationDto(summary.StartingDifficulty, AdaptationRulesDto.Current, summary.Events);
    }

    /// <inheritdoc/>
    public Task<AttemptAdaptationDto?> GetAttemptAdaptationAsync(Guid id, Guid attemptId, CancellationToken cancellationToken) =>
        db.Set<PlayerAdaptation>().AsNoTracking().Where(item => item.Id == id).SelectMany(item => item.Events)
            .Where(entry => entry.AttemptId == attemptId).Select(entry => new AttemptAdaptationDto((int)entry.OldValue, (int)entry.NewValue, entry.Reason))
            .SingleOrDefaultAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<AdaptationWriteResult> TrySaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return AdaptationWriteResult.Saved;
        }
        catch (DbUpdateConcurrencyException error)
        {
            var adaptationConflict = error.Entries.Any(entry => entry.Entity is PlayerAdaptation or AdaptationEvent);
            db.ChangeTracker.Clear();
            return adaptationConflict ? AdaptationWriteResult.AdaptationConflict : AdaptationWriteResult.AttemptConflict;
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "PK_PlayerAdaptations" or "IX_PlayerAdaptationEvents_AttemptId"
        } conflict)
        {
            db.ChangeTracker.Clear();
            return conflict.ConstraintName == "PK_PlayerAdaptations" ? AdaptationWriteResult.AdaptationConflict : AdaptationWriteResult.AttemptConflict;
        }
    }

    /// <summary>
    /// Добавляет состояние в контекст
    /// </summary>
    public void Add(PlayerAdaptation adaptation) => db.Add(adaptation);
}
