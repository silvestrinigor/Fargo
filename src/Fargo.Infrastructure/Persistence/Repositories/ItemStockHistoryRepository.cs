using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Articles;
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
        SELECT DISTINCT stock.article_guid AS value
        FROM item_events AS stock
        INNER JOIN events AS event
            ON event.guid = stock.guid
        INNER JOIN articles AS article
            ON article.guid = stock.article_guid
        WHERE stock.stock_effect IS NOT NULL
          AND article.tracking_mode = {(int)ArticleTrackingMode.Event}
          AND stock.item_event_type <> {(short)ItemEventType.StockOpeningBalance}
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
        // concurrently is either deleted and counted, or neither. Deleting the events rows cascades to item_events.
        //
        // Every stock event counts the same way as in the inventory queries: an increase is plus, a decrease is minus,
        // per owning container. The two halves of a move share their instant, so the cutoff never splits them. Earlier
        // opening balances are deleted and summed too, so they fold into the new ones, but they are not counted as
        // compacted events. Stock events belong to their container, so every net is of a container that exists.
        //
        // The first row carries the count and no container; the others carry one net per container.
        FormattableString query = $"""
        WITH deleted AS
        (
            DELETE FROM events AS event
            USING item_events AS stock
            WHERE stock.guid = event.guid
              AND stock.article_guid = {articleGuid}
              AND stock.stock_effect IS NOT NULL
              AND event.occurred_at < {cutoff}
            RETURNING
                stock.item_event_type AS item_event_type,
                stock.item_guid AS container_guid,
                CASE WHEN stock.stock_effect = {(short)StockEffect.Increase} THEN stock.quantity ELSE -stock.quantity END AS signed
        )
        SELECT
            NULL::uuid AS container_guid,
            0::double precision AS net,
            COUNT(*) FILTER (WHERE item_event_type <> {(short)ItemEventType.StockOpeningBalance}) AS compacted_event_count
        FROM deleted
        UNION ALL
        SELECT
            deleted.container_guid,
            SUM(deleted.signed),
            0::bigint
        FROM deleted
        GROUP BY deleted.container_guid
        HAVING SUM(deleted.signed) <> 0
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
