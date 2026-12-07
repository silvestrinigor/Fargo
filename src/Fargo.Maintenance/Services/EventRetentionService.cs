using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Retention;
using Fargo.Application.Dtos.Retention;
using Fargo.Application.Persistence.Repositories;
using Fargo.Maintenance.Options;
using Microsoft.Extensions.Options;

namespace Fargo.Maintenance.Services;

/// <summary>
/// Applies the <c>EventRetention</c> setting, once at startup and then every <see cref="EventRetentionOptions.Interval"/>.
/// </summary>
/// <remarks>
/// <para>
/// A run first deletes expired events in batches, then compacts the stock events of each event-tracked article into
/// opening balances, one article per transaction and scope, so a failure on one article leaves the others done.
/// </para>
/// <para>
/// The job lock is held for the whole run; another instance that finds it taken skips its run. Correctness does not
/// depend on it: each compaction holds the article's stock lock and computes its balances from exactly the rows it
/// deletes.
/// </para>
/// </remarks>
public sealed class EventRetentionService(
    IServiceScopeFactory scopeFactory,
    IOptions<EventRetentionOptions> options,
    TimeProvider timeProvider,
    ILogger<EventRetentionService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;

        using var timer = new PeriodicTimer(settings.Interval, timeProvider);

        try
        {
            do
            {
                await RunOnceAsync(settings, stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
    }

    internal async Task RunOnceAsync(EventRetentionOptions settings, CancellationToken cancellationToken)
    {
        try
        {
            await using var lockScope = scopeFactory.CreateAsyncScope();

            var retention = lockScope.ServiceProvider.GetRequiredService<IRetentionRepository>();

            await using var jobLock = await retention.TryAcquireJobLockAsync(RetentionJob.Events, cancellationToken);

            if (jobLock is null)
            {
                logger.EventRetentionSkipped();

                return;
            }

            EventRetentionRunDto run;

            await using (var scope = scopeFactory.CreateAsyncScope())
            {
                run = await scope.ServiceProvider
                    .GetRequiredService<ICommandHandler<PurgeExpiredEventsCommand, EventRetentionRunDto>>()
                    .HandleAsync(new PurgeExpiredEventsCommand(settings.BatchSize), cancellationToken);
            }

            if (run.StockCutoff is not { } cutoff || run.StockRetention is not { } stockRetention)
            {
                return;
            }

            foreach (var articleGuid in run.ArticlesToCompact)
            {
                await CompactAsync(articleGuid, cutoff, stockRetention, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.EventRetentionFailed(exception);
        }
    }

    private async Task CompactAsync(
        Guid articleGuid,
        DateTimeOffset cutoff,
        TimeSpan retention,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();

            await scope.ServiceProvider
                .GetRequiredService<ICommandHandler<CompactArticleStockCommand, ArticleStockCompactionDto>>()
                .HandleAsync(new CompactArticleStockCommand(articleGuid, cutoff, retention), cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // For example the article was deleted meanwhile. Its transaction rolled back; the next run tries again.
            logger.StockCompactionFailed(exception, articleGuid);
        }
    }
}
