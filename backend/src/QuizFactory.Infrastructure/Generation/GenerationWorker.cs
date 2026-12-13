using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QuizFactory.Application.Common.Interfaces;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Application.Exceptions;
using QuizFactory.Application.Features.Generation;
using QuizFactory.Domain.Enums;

namespace QuizFactory.Infrastructure.Generation;

/// <summary>
/// Единственный обработчик очереди PostgreSQL
/// </summary>
public sealed class GenerationWorker(
    IServiceScopeFactory scopes, IConfiguration configuration, GenerationQueueSignal signal, ILogger<GenerationWorker> logger) : BackgroundService
{
    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("Postgres")))
            return;

        var recover = true;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var services = scope.ServiceProvider;
                var jobs = services.GetRequiredService<IGenerationJobRepository>();
                var active = await jobs.ListActiveAsync(stoppingToken);
                if (recover)
                {
                    foreach (var stale in active.Where(item => item.State == GenerationState.Running))
                        stale.Recover();

                    await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(stoppingToken);
                    recover = false;
                }
                if (active.FirstOrDefault(item => item.State == GenerationState.Pending) is { } job)
                {
                    try
                    {
                        await services.GetRequiredService<GenerationPipeline>().RunAsync(job, (kind, round, rejected, repaired) =>
                        {
                            logger.LogInformation("Generation job {JobId}, quiz {QuizKind}, round {Round}: rejected slots [{RejectedSlots}]", job.Id, kind, round, rejected);
                            if (repaired > 0)
                                logger.LogInformation("Generation job {JobId}, quiz {QuizKind}, round {Round}: quote_repaired={RepairedQuoteCount}", job.Id, kind, round, repaired);
                        }, stoppingToken);
                    }
                    catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                    {
                        await FailAsync(job.Id, ex, stoppingToken);
                    }
                    continue;
                }
            }
            catch (Exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError("Could not process the generation queue. Retrying shortly.");
                recover = true;
                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                continue;
            }
            await signal.WaitAsync(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }

    /// <summary>
    /// Использует новую область после отката транзакции
    /// </summary>
    private async Task FailAsync(Guid id, Exception exception, CancellationToken token)
    {
        await using var scope = scopes.CreateAsyncScope();
        var jobs = scope.ServiceProvider.GetRequiredService<IGenerationJobRepository>();
        var job = await jobs.GetAsync(id, token);

        if (job is null || job.State == GenerationState.Completed)
            return;

        if (job.State == GenerationState.Pending)
            job.Start();

        job.Fail(exception is GenerationException failure ? failure.Message : $"Generation failed during {job.Stage}. Please retry.");

        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(token);

        logger.LogWarning("Generation job {JobId} failed during {Stage} ({ErrorType})", id, job.Stage, exception.GetType().Name);
    }
}
