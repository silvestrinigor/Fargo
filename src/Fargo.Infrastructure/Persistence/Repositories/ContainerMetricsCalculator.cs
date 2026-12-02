using Fargo.Core.Entities.Articles;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Persistence.Repositories;

/// <summary>
/// The mass of what is directly inside containers, calculated from the items and the stock events.
/// </summary>
internal static class ContainerMetricsCalculator
{
    /// <param name="DirectContainedMassInGrams">What is directly inside, without the contents of nested containers.</param>
    /// <param name="UnknownMassCount">Items and event-tracked articles without a mass, counted as zero.</param>
    internal sealed record Figure(Guid ContainerGuid, double DirectContainedMassInGrams, int UnknownMassCount);

    /// <summary>
    /// A figure for each of <paramref name="containerGuids"/> that is a container item. Other guids give no row.
    /// </summary>
    /// <remarks>
    /// An item counts as the mass of its article. Event-tracked stock counts as its net quantity in the container
    /// times the unit mass; a net that is zero or negative counts as nothing. The statement reads one snapshot, so
    /// the items and the events it combines are consistent with each other.
    /// </remarks>
    public static async Task<IReadOnlyList<Figure>> CalculateAsync(
        DbContext context,
        IReadOnlyCollection<Guid> containerGuids,
        CancellationToken cancellationToken)
    {
        if (containerGuids.Count == 0)
        {
            return [];
        }

        var guids = containerGuids.ToArray();

        FormattableString query = $"""
        WITH containers AS
        (
            SELECT item.guid
            FROM items AS item
            INNER JOIN articles AS article
                ON article.guid = item.article_guid
            WHERE item.guid = ANY({guids}::uuid[])
              AND article.article_type = {(int)ArticleType.Container}
        ),
        item_stock AS
        (
            SELECT
                item.parent_item_container_guid AS container_guid,
                COALESCE(SUM(article.mass_in_grams), 0) AS mass,
                COUNT(*) FILTER (WHERE article.mass_in_grams IS NULL) AS unknown
            FROM items AS item
            INNER JOIN articles AS article
                ON article.guid = item.article_guid
            WHERE item.parent_item_container_guid = ANY({guids}::uuid[])
            GROUP BY item.parent_item_container_guid
        ),
        event_net AS
        (
            SELECT
                stock.container_guid,
                stock_event.article_guid,
                SUM(stock.quantity) AS net
            FROM item_events AS stock_event
            CROSS JOIN LATERAL
            (
                VALUES
                    (stock_event.to_item_container_guid, stock_event.quantity),
                    (stock_event.from_item_container_guid, -stock_event.quantity)
            ) AS stock(container_guid, quantity)
            WHERE stock_event.item_guid IS NULL
              AND stock.container_guid = ANY({guids}::uuid[])
            GROUP BY stock.container_guid, stock_event.article_guid
            HAVING SUM(stock.quantity) > 0
        ),
        event_stock AS
        (
            SELECT
                net.container_guid,
                COALESCE(SUM(net.net * article.mass_in_grams), 0) AS mass,
                COUNT(*) FILTER (WHERE article.mass_in_grams IS NULL) AS unknown
            FROM event_net AS net
            INNER JOIN articles AS article
                ON article.guid = net.article_guid
            GROUP BY net.container_guid
        )
        SELECT
            container.guid AS container_guid,
            (COALESCE(item_stock.mass, 0) + COALESCE(event_stock.mass, 0))::double precision AS direct_contained_mass_in_grams,
            (COALESCE(item_stock.unknown, 0) + COALESCE(event_stock.unknown, 0))::integer AS unknown_mass_count
        FROM containers AS container
        LEFT JOIN item_stock
            ON item_stock.container_guid = container.guid
        LEFT JOIN event_stock
            ON event_stock.container_guid = container.guid;
        """;

        return await context.Database.SqlQuery<Figure>(query).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Stores the figures, replacing the stored figure of a container that has one.
    /// </summary>
    public static async Task StoreAsync(
        DbContext context,
        IReadOnlyList<Figure> figures,
        DateTimeOffset calculatedAt,
        CancellationToken cancellationToken)
    {
        if (figures.Count == 0)
        {
            return;
        }

        var guids = figures.Select(f => f.ContainerGuid).ToArray();
        var masses = figures.Select(f => f.DirectContainedMassInGrams).ToArray();
        var unknowns = figures.Select(f => f.UnknownMassCount).ToArray();

        FormattableString statement = $"""
        INSERT INTO item_container_metrics
            (container_guid, direct_contained_mass_in_grams, unknown_mass_count, calculated_at)
        SELECT figure.container_guid, figure.mass, figure.unknown, {calculatedAt}
        FROM unnest({guids}::uuid[], {masses}::double precision[], {unknowns}::integer[])
            AS figure(container_guid, mass, unknown)
        ON CONFLICT (container_guid) DO UPDATE SET
            direct_contained_mass_in_grams = EXCLUDED.direct_contained_mass_in_grams,
            unknown_mass_count = EXCLUDED.unknown_mass_count,
            calculated_at = EXCLUDED.calculated_at;
        """;

        await context.Database.ExecuteSqlInterpolatedAsync(statement, cancellationToken);
    }
}
