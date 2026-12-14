using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class RetentionRepository(FargoDbContext context) : IRetentionRepository
{
    // Session-level advisory locks, one per job, held while a run lasts.
    private const long EventRetentionJobLockKey = 0x_7A60_5E7E_0001_0001;

    private const long AuditLogRetentionJobLockKey = 0x_7A60_5E7E_0001_0002;

    public async Task<IAsyncDisposable?> TryAcquireJobLockAsync(
        RetentionJob job,
        CancellationToken cancellationToken = default)
    {
        var key = job switch
        {
            RetentionJob.Events => EventRetentionJobLockKey,
            RetentionJob.AuditLogs => AuditLogRetentionJobLockKey,
            _ => throw new ArgumentOutOfRangeException(nameof(job), job, "Unknown retention job."),
        };

        // A session lock lives on the connection, so the connection stays open until the handle is disposed.
        await context.Database.OpenConnectionAsync(cancellationToken);

        try
        {
            // SingleAsync wraps the query and reads the column "Value", so the alias must be quoted to keep its case.
            var acquired = await context.Database
                .SqlQuery<bool>($"SELECT pg_try_advisory_lock({key}) AS \"Value\"")
                .SingleAsync(cancellationToken);

            if (acquired)
            {
                return new JobLock(context, key);
            }
        }
        catch
        {
            await context.Database.CloseConnectionAsync();

            throw;
        }

        await context.Database.CloseConnectionAsync();

        return null;
    }

    public Task<int> DeleteEventsBeforeAsync(
        EventType eventType,
        DateTimeOffset cutoff,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        // Deleting the events row cascades to the derived table. Item events are plain item history now and go
        // with the generic delete. Stock events need their own branch below: event-tracked stock is compacted, never
        // deleted outright, so only the history-only stock events of entity-tracked articles are purged.
        FormattableString query = $"""
        DELETE FROM events
        WHERE guid IN
        (
            SELECT guid
            FROM events
            WHERE event_type = {(int)eventType}
              AND occurred_at < {cutoff}
            ORDER BY occurred_at
            LIMIT {batchSize}
        )
        """;

        if (eventType == EventType.Stock)
        {
            // Only the stock events of entity-tracked articles, which are history only. The stock events of
            // event-tracked articles are compacted into opening balances instead.
            query = $"""
            DELETE FROM events
            WHERE guid IN
            (
                SELECT event.guid
                FROM events AS event
                INNER JOIN stock_events AS stock_event
                    ON stock_event.guid = event.guid
                INNER JOIN articles AS stocked_article
                    ON stocked_article.guid = stock_event.article_guid
                WHERE event.event_type = {(int)EventType.Stock}
                  AND event.occurred_at < {cutoff}
                  AND stocked_article.tracking_mode <> {(int)ArticleTrackingMode.Event}
                ORDER BY event.occurred_at
                LIMIT {batchSize}
            )
            """;
        }

        return context.Database.ExecuteSqlInterpolatedAsync(query, cancellationToken);
    }

    public Task<int> DeleteAuditLogsBeforeAsync(
        DateTimeOffset cutoff,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        FormattableString query = $"""
        DELETE FROM audit_logs
        WHERE guid IN
        (
            SELECT guid
            FROM audit_logs
            WHERE occurred_at < {cutoff}
            ORDER BY occurred_at
            LIMIT {batchSize}
        )
        """;

        return context.Database.ExecuteSqlInterpolatedAsync(query, cancellationToken);
    }

    public Task<bool> AnyEventBeforeAsync(
        IReadOnlyCollection<EventType> eventTypes,
        DateTimeOffset cutoff,
        CancellationToken cancellationToken = default)
        => context.Events
            .AsNoTracking()
            .AnyAsync(e => eventTypes.Contains(e.EventType) && e.OccurredAt < cutoff, cancellationToken);

    public Task<bool> AnyAuditLogBeforeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default)
        => context.AuditLogs.AsNoTracking().AnyAsync(a => a.OccurredAt < cutoff, cancellationToken);

    private sealed class JobLock(FargoDbContext context, long key) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_unlock({key})");
            }
            finally
            {
                await context.Database.CloseConnectionAsync();
            }
        }
    }
}
