using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Persistence.Repositories;

/// <summary>
/// The mass and the volume of what is directly inside containers, calculated from the items and the stock events.
/// </summary>
internal static class ContainerMetricsCalculator
{
    /// <param name="DirectContainedMassInGrams">What is directly inside, without the contents of nested containers.</param>
    /// <param name="UnknownMassCount">Items and event-tracked articles without a mass, counted as zero.</param>
    /// <param name="DirectContainedVolumeInCubicMillimeters">The volumes of what is directly inside.</param>
    /// <param name="UnknownVolumeCount">Items and event-tracked articles without a volume, counted as zero.</param>
    /// <param name="DirectLostMassInGrams">The lost items and the lost event-tracked stock directly inside.</param>
    /// <param name="DirectLostVolumeInCubicMillimeters">The volumes of the lost items and lost stock directly inside.</param>
    internal sealed record Figure(
        Guid ContainerGuid,
        double DirectContainedMassInGrams,
        int UnknownMassCount,
        double DirectContainedVolumeInCubicMillimeters,
        int UnknownVolumeCount,
        double DirectLostMassInGrams,
        double DirectLostVolumeInCubicMillimeters);

    /// <summary>
    /// A figure for each of <paramref name="containerGuids"/> that is a container item. Other guids give no row.
    /// </summary>
    /// <remarks>
    /// An item counts as the mass and the volume (its three dimensions multiplied) of its article.
    /// Event-tracked stock counts as its net quantity in the container times the unit mass and volume; a net that is
    /// zero or negative counts as nothing. The lost figure holds what is lost by its own status: items marked lost, and the lost
    /// balance (lost minus found quantities) of event-tracked stock, which the net does not include. Whether the container is
    /// itself lost is for the query to decide. The statement reads one snapshot, so the items and the events it combines are
    /// consistent with each other.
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
                COUNT(*) FILTER (WHERE article.mass_in_grams IS NULL) AS unknown,
                COALESCE(SUM(dimension.x_in_millimeters * dimension.y_in_millimeters * dimension.z_in_millimeters), 0) AS volume,
                COUNT(*) FILTER (WHERE dimension.x_in_millimeters IS NULL OR dimension.y_in_millimeters IS NULL OR dimension.z_in_millimeters IS NULL) AS unknown_volume
            FROM items AS item
            INNER JOIN articles AS article
                ON article.guid = item.article_guid
            LEFT JOIN article_dimensions AS dimension
                ON dimension.article_guid = article.guid
            WHERE item.parent_item_container_guid = ANY({guids}::uuid[])
              AND item.status = {(short)ItemStatus.Active}
            GROUP BY item.parent_item_container_guid
        ),
        event_net AS
        (
            SELECT
                stock.item_guid AS container_guid,
                stock.article_guid,
                SUM(CASE WHEN stock.stock_effect = {(short)StockEffect.Increase} THEN stock.quantity ELSE -stock.quantity END) AS net
            FROM item_events AS stock
            INNER JOIN articles AS stocked_article
                ON stocked_article.guid = stock.article_guid
            WHERE stock.stock_effect IS NOT NULL
              AND stocked_article.tracking_mode = {(int)ArticleTrackingMode.Event}
              AND stock.item_guid = ANY({guids}::uuid[])
            GROUP BY stock.item_guid, stock.article_guid
            HAVING SUM(CASE WHEN stock.stock_effect = {(short)StockEffect.Increase} THEN stock.quantity ELSE -stock.quantity END) > 0
        ),
        item_lost AS
        (
            SELECT
                item.parent_item_container_guid AS container_guid,
                COALESCE(SUM(article.mass_in_grams), 0) AS mass,
                COALESCE(SUM(dimension.x_in_millimeters * dimension.y_in_millimeters * dimension.z_in_millimeters), 0) AS volume
            FROM items AS item
            INNER JOIN articles AS article
                ON article.guid = item.article_guid
            LEFT JOIN article_dimensions AS dimension
                ON dimension.article_guid = article.guid
            WHERE item.parent_item_container_guid = ANY({guids}::uuid[])
              AND item.status = {(short)ItemStatus.Lost}
            GROUP BY item.parent_item_container_guid
        ),
        event_lost_net AS
        (
            SELECT
                stock.item_guid AS container_guid,
                stock.article_guid,
                SUM(
                    CASE
                        WHEN stock.item_event_type = {(short)ItemEventType.StockLost} THEN stock.quantity
                        WHEN stock.item_event_type = {(short)ItemEventType.StockFound} THEN -stock.quantity
                        ELSE 0
                    END) AS net
            FROM item_events AS stock
            INNER JOIN articles AS stocked_article
                ON stocked_article.guid = stock.article_guid
            WHERE stock.item_event_type IN ({(short)ItemEventType.StockLost}, {(short)ItemEventType.StockFound})
              AND stocked_article.tracking_mode = {(int)ArticleTrackingMode.Event}
              AND stock.item_guid = ANY({guids}::uuid[])
            GROUP BY stock.item_guid, stock.article_guid
            HAVING SUM(
                CASE
                    WHEN stock.item_event_type = {(short)ItemEventType.StockLost} THEN stock.quantity
                    WHEN stock.item_event_type = {(short)ItemEventType.StockFound} THEN -stock.quantity
                    ELSE 0
                END) > 0
        ),
        event_lost AS
        (
            SELECT
                net.container_guid,
                COALESCE(SUM(net.net * article.mass_in_grams), 0) AS mass,
                COALESCE(SUM(net.net * dimension.x_in_millimeters * dimension.y_in_millimeters * dimension.z_in_millimeters), 0) AS volume
            FROM event_lost_net AS net
            INNER JOIN articles AS article
                ON article.guid = net.article_guid
            LEFT JOIN article_dimensions AS dimension
                ON dimension.article_guid = article.guid
            GROUP BY net.container_guid
        ),
        event_stock AS
        (
            SELECT
                net.container_guid,
                COALESCE(SUM(net.net * article.mass_in_grams), 0) AS mass,
                COUNT(*) FILTER (WHERE article.mass_in_grams IS NULL) AS unknown,
                COALESCE(SUM(net.net * dimension.x_in_millimeters * dimension.y_in_millimeters * dimension.z_in_millimeters), 0) AS volume,
                COUNT(*) FILTER (WHERE dimension.x_in_millimeters IS NULL OR dimension.y_in_millimeters IS NULL OR dimension.z_in_millimeters IS NULL) AS unknown_volume
            FROM event_net AS net
            INNER JOIN articles AS article
                ON article.guid = net.article_guid
            LEFT JOIN article_dimensions AS dimension
                ON dimension.article_guid = article.guid
            GROUP BY net.container_guid
        )
        SELECT
            container.guid AS container_guid,
            (COALESCE(item_stock.mass, 0) + COALESCE(event_stock.mass, 0))::double precision AS direct_contained_mass_in_grams,
            (COALESCE(item_stock.unknown, 0) + COALESCE(event_stock.unknown, 0))::integer AS unknown_mass_count,
            (COALESCE(item_stock.volume, 0) + COALESCE(event_stock.volume, 0))::double precision AS direct_contained_volume_in_cubic_millimeters,
            (COALESCE(item_stock.unknown_volume, 0) + COALESCE(event_stock.unknown_volume, 0))::integer AS unknown_volume_count,
            (COALESCE(item_lost.mass, 0) + COALESCE(event_lost.mass, 0))::double precision AS direct_lost_mass_in_grams,
            (COALESCE(item_lost.volume, 0) + COALESCE(event_lost.volume, 0))::double precision AS direct_lost_volume_in_cubic_millimeters
        FROM containers AS container
        LEFT JOIN item_stock
            ON item_stock.container_guid = container.guid
        LEFT JOIN event_stock
            ON event_stock.container_guid = container.guid
        LEFT JOIN item_lost
            ON item_lost.container_guid = container.guid
        LEFT JOIN event_lost
            ON event_lost.container_guid = container.guid;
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
        var volumes = figures.Select(f => f.DirectContainedVolumeInCubicMillimeters).ToArray();
        var unknownVolumes = figures.Select(f => f.UnknownVolumeCount).ToArray();
        var lostMasses = figures.Select(f => f.DirectLostMassInGrams).ToArray();
        var lostVolumes = figures.Select(f => f.DirectLostVolumeInCubicMillimeters).ToArray();

        FormattableString statement = $"""
        INSERT INTO item_container_metrics
            (container_guid, direct_contained_mass_in_grams, unknown_mass_count,
             direct_contained_volume_in_cubic_millimeters, unknown_volume_count,
             direct_lost_mass_in_grams, direct_lost_volume_in_cubic_millimeters, calculated_at)
        SELECT figure.container_guid, figure.mass, figure.unknown, figure.volume, figure.unknown_volume,
               figure.lost_mass, figure.lost_volume, {calculatedAt}
        FROM unnest(
                {guids}::uuid[],
                {masses}::double precision[],
                {unknowns}::integer[],
                {volumes}::double precision[],
                {unknownVolumes}::integer[],
                {lostMasses}::double precision[],
                {lostVolumes}::double precision[])
            AS figure(container_guid, mass, unknown, volume, unknown_volume, lost_mass, lost_volume)
        ON CONFLICT (container_guid) DO UPDATE SET
            direct_contained_mass_in_grams = EXCLUDED.direct_contained_mass_in_grams,
            unknown_mass_count = EXCLUDED.unknown_mass_count,
            direct_contained_volume_in_cubic_millimeters = EXCLUDED.direct_contained_volume_in_cubic_millimeters,
            unknown_volume_count = EXCLUDED.unknown_volume_count,
            direct_lost_mass_in_grams = EXCLUDED.direct_lost_mass_in_grams,
            direct_lost_volume_in_cubic_millimeters = EXCLUDED.direct_lost_volume_in_cubic_millimeters,
            calculated_at = EXCLUDED.calculated_at;
        """;

        await context.Database.ExecuteSqlInterpolatedAsync(statement, cancellationToken);
    }
}
