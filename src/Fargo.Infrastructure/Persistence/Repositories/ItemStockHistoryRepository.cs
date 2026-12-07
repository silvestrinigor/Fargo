using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class ItemStockHistoryRepository(FargoDbContext context) : IItemStockHistoryRepository
{
    // The class key of the two-key advisory lock form. The two-key and the single-key forms are separate key spaces in
    // PostgreSQL, so these locks never collide with ContainmentLockKey or the hierarchy locks. The second key is a hash
    // of the article guid; two articles with the same hash only wait for each other.
    private const int ArticleStockLockClass = 0x5EC0_57C4;

    public async Task AcquireArticleStockLockAsync(
        Guid articleGuid,
        bool exclusive,
        CancellationToken cancellationToken = default)
    {
        // Transaction-scoped: released when the surrounding transaction ends, so it must run inside one (both callers
        // are transactional commands); otherwise it would release after this statement.
        FormattableString query = $"SELECT pg_advisory_xact_lock_shared({ArticleStockLockClass}, hashtext({articleGuid}::text))";

        if (exclusive)
        {
            query = $"SELECT pg_advisory_xact_lock({ArticleStockLockClass}, hashtext({articleGuid}::text))";
        }

        await context.Database.ExecuteSqlInterpolatedAsync(query, cancellationToken);
    }

    public Task<DateTimeOffset?> GetHorizonAsync(Guid articleGuid, CancellationToken cancellationToken = default)
        => context.ArticleItemEventCompactions
            .AsNoTracking()
            .Where(c => c.ArticleGuid == articleGuid)
            .Select(c => (DateTimeOffset?)c.CompactedThrough)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<DateTimeOffset?> GetLatestHorizonAsync(
        IReadOnlyCollection<Guid>? articleGuids,
        CancellationToken cancellationToken = default)
    {
        var query = context.ArticleItemEventCompactions.AsNoTracking();

        if (articleGuids is { Count: > 0 })
        {
            query = query.Where(c => articleGuids.Contains(c.ArticleGuid));
        }

        return query.MaxAsync(c => (DateTimeOffset?)c.CompactedThrough, cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> GetArticlesToCompactAsync(
        DateTimeOffset cutoff,
        CancellationToken cancellationToken = default)
    {
        FormattableString query = $"""
        SELECT DISTINCT moviment.article_guid AS value
        FROM article_item_events AS moviment
        INNER JOIN events AS event
            ON event.guid = moviment.guid
        WHERE moviment.item_guid IS NULL
          AND moviment.article_item_event_type <> {(short)ArticleItemEventType.OpeningBalance}
          AND event.occurred_at < {cutoff}
        """;

        return await context.Database.SqlQuery<Guid>(query).ToListAsync(cancellationToken);
    }

    public async Task<CompactedStock> DeleteStockEventsBeforeAsync(
        Guid articleGuid,
        DateTimeOffset cutoff,
        CancellationToken cancellationToken = default)
    {
        // One statement: the DELETE returns the rows it removed and the SELECT sums exactly those, so an event inserted
        // concurrently is either deleted and counted, or neither. Deleting the events rows cascades to article_item_events.
        //
        // Every type counts the same way as in the inventory queries: quantity into a container is plus, quantity out
        // of it is minus. Earlier opening balances are deleted and summed too, so they fold into the new ones, but they
        // are not counted as compacted events. Legacy events with no container and the stock of deleted containers do
        // not count in today's stock, so they get no balance.
        //
        // The first row carries the count and no container; the others carry one net per container.
        FormattableString query = $"""
        WITH deleted AS
        (
            DELETE FROM events AS event
            USING article_item_events AS moviment
            WHERE moviment.guid = event.guid
              AND moviment.article_guid = {articleGuid}
              AND moviment.item_guid IS NULL
              AND event.occurred_at < {cutoff}
            RETURNING
                moviment.article_item_event_type AS article_item_event_type,
                moviment.from_item_container_guid AS from_guid,
                moviment.to_item_container_guid AS to_guid,
                moviment.quantity AS quantity
        ),
        moves AS
        (
            SELECT to_guid AS container_guid, quantity FROM deleted WHERE to_guid IS NOT NULL
            UNION ALL
            SELECT from_guid AS container_guid, -quantity FROM deleted WHERE from_guid IS NOT NULL
        )
        SELECT
            NULL::uuid AS container_guid,
            0::double precision AS net,
            COUNT(*) FILTER (WHERE article_item_event_type <> {(short)ArticleItemEventType.OpeningBalance}) AS compacted_event_count
        FROM deleted
        UNION ALL
        SELECT
            moves.container_guid,
            SUM(moves.quantity),
            0::bigint
        FROM moves
        WHERE EXISTS (SELECT 1 FROM items WHERE items.guid = moves.container_guid)
        GROUP BY moves.container_guid
        HAVING SUM(moves.quantity) <> 0
        """;

        var rows = await context.Database.SqlQuery<CompactedStockRow>(query).ToListAsync(cancellationToken);

        return new CompactedStock(
            rows.Where(r => r.ContainerGuid is null).Sum(r => r.CompactedEventCount),
            [.. rows
                .Where(r => r.ContainerGuid is not null)
                .Select(r => new ContainerNet(r.ContainerGuid!.Value, r.Net))
                .OrderBy(n => n.ContainerGuid)]);
    }

    public Task<ArticleItemEventCompaction?> GetCompactionAsync(Guid articleGuid, CancellationToken cancellationToken = default)
        => context.ArticleItemEventCompactions.SingleOrDefaultAsync(c => c.ArticleGuid == articleGuid, cancellationToken);

    public void AddCompaction(ArticleItemEventCompaction compaction) => context.ArticleItemEventCompactions.Add(compaction);

    internal sealed record CompactedStockRow(Guid? ContainerGuid, double Net, long CompactedEventCount);
}
