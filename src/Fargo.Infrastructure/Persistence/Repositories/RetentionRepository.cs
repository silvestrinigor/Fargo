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
        // Deleting the events row cascades to the derived table. For item events only the events of entity-tracked
        // items go: the stock events of event-tracked articles are compacted, never deleted outright.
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

        if (eventType == EventType.Container)
        {
            // Item events, except the stock events of event-tracked articles, which are compacted instead. The stock
            // events of entity items are history only, so they go with the rest.
            query = $"""
            DELETE FROM events
            WHERE guid IN
            (
                SELECT event.guid
                FROM events AS event
                INNER JOIN item_events AS item_event
                    ON item_event.guid = event.guid
                LEFT JOIN articles AS stocked_article
                    ON stocked_article.guid = item_event.article_guid
                WHERE event.event_type = {(int)EventType.Container}
                  AND event.occurred_at < {cutoff}
                  AND (item_event.stock_effect IS NULL
                       OR stocked_article.tracking_mode <> {(int)ArticleTrackingMode.Event})
                ORDER BY event.occurred_at
                LIMIT {batchSize}
            )
            """;
        }

        if (eventType == EventType.Item)
        {
            query = $"""
            DELETE FROM events
            WHERE guid IN
            (
                SELECT event.guid
                FROM events AS event
                INNER JOIN article_item_events AS moviment
                    ON moviment.guid = event.guid
                WHERE event.event_type = {(int)EventType.Item}
                  AND moviment.item_guid IS NOT NULL
                  AND event.occurred_at < {cutoff}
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
