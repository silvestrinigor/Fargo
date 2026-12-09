using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Events;
using Fargo.Core.Units;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class ContainerMetricsRepository(FargoDbContext context) : IContainerMetricsRepository
{
    public async Task<IReadOnlyCollection<Guid>> TakeMarkedContainersAsync(
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        // SKIP LOCKED: a row another process is taking is left to it, so two instances never take the same container.
        // A container marked again after it was taken gets a new row, so its next change is not lost.
        FormattableString query = $"""
        DELETE FROM item_container_metrics_dirty
        WHERE container_guid IN
        (
            SELECT container_guid
            FROM item_container_metrics_dirty
            ORDER BY marked_at, container_guid
            LIMIT {batchSize}
            FOR UPDATE SKIP LOCKED
        )
        RETURNING container_guid;
        """;

        return await context.Database.SqlQuery<Guid>(query).ToListAsync(cancellationToken);
    }

    public async Task MarkContainersAsync(
        IReadOnlyCollection<Guid> containerGuids,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(containerGuids);

        if (containerGuids.Count == 0)
        {
            return;
        }

        var guids = containerGuids.ToArray();

        FormattableString statement = $"""
        INSERT INTO item_container_metrics_dirty (container_guid)
        SELECT unnest({guids}::uuid[])
        ON CONFLICT DO NOTHING;
        """;

        await context.Database.ExecuteSqlInterpolatedAsync(statement, cancellationToken);
    }

    public async Task<IReadOnlyCollection<Guid>> RecalculateAsync(
        IReadOnlyCollection<Guid> containerGuids,
        DateTimeOffset calculatedAt,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(containerGuids);

        var figures = await ContainerMetricsCalculator.CalculateAsync(context, containerGuids, cancellationToken);

        var guids = figures.Select(f => f.ContainerGuid).ToArray();

        var stored = (await context.Database
            .SqlQuery<ContainerMetricsCalculator.Figure>($"""
                SELECT
                    container_guid,
                    direct_contained_mass_in_grams,
                    unknown_mass_count,
                    direct_contained_volume_in_cubic_millimeters,
                    unknown_volume_count,
                    direct_lost_mass_in_grams,
                    direct_lost_volume_in_cubic_millimeters
                FROM item_container_metrics
                WHERE container_guid = ANY({guids}::uuid[])
                """)
            .ToListAsync(cancellationToken))
            .ToDictionary(f => f.ContainerGuid);

        await ContainerMetricsCalculator.StoreAsync(context, figures, calculatedAt, cancellationToken);

        return
        [
            .. figures
                .Where(f => !stored.TryGetValue(f.ContainerGuid, out var before)
                    || before.UnknownMassCount != f.UnknownMassCount
                    || before.UnknownVolumeCount != f.UnknownVolumeCount
                    || Math.Abs(before.DirectLostMassInGrams - f.DirectLostMassInGrams) > 1e-9
                    || Math.Abs(before.DirectLostVolumeInCubicMillimeters - f.DirectLostVolumeInCubicMillimeters) > 1e-6
                    || Math.Abs(before.DirectContainedMassInGrams - f.DirectContainedMassInGrams) > 1e-9
                    || Math.Abs(before.DirectContainedVolumeInCubicMillimeters - f.DirectContainedVolumeInCubicMillimeters) > 1e-6)
                .Select(f => f.ContainerGuid)
        ];
    }

    public async Task<IReadOnlyCollection<Guid>> GetContainerGuidsAfterAsync(
        Guid? after,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        FormattableString query = $"""
        SELECT item.guid
        FROM items AS item
        INNER JOIN articles AS article
            ON article.guid = item.article_guid
        WHERE article.article_type = {(int)ArticleType.Container}
          AND ({after}::uuid IS NULL OR item.guid > {after}::uuid)
        ORDER BY item.guid
        LIMIT {batchSize};
        """;

        return await context.Database.SqlQuery<Guid>(query).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<Guid>> GetAncestorsWithMaxMassAsync(
        IReadOnlyCollection<Guid> containerGuids,
        int maxDepth,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(containerGuids);

        if (containerGuids.Count == 0)
        {
            return [];
        }

        var guids = containerGuids.ToArray();

        FormattableString query = $"""
        WITH RECURSIVE ancestors AS
        (
            SELECT item.parent_item_container_guid AS guid, 1 AS depth
            FROM items AS item
            WHERE item.guid = ANY({guids}::uuid[])
              AND item.parent_item_container_guid IS NOT NULL

            UNION

            SELECT parent.parent_item_container_guid, ancestors.depth + 1
            FROM ancestors
            INNER JOIN items AS parent
                ON parent.guid = ancestors.guid
            WHERE parent.parent_item_container_guid IS NOT NULL
              AND ancestors.depth < {maxDepth}
        )
        SELECT DISTINCT ancestors.guid
        FROM ancestors
        INNER JOIN items AS item
            ON item.guid = ancestors.guid
        INNER JOIN article_containers AS container
            ON container.article_guid = item.article_guid
        WHERE container.max_mass_value IS NOT NULL;
        """;

        return await context.Database.SqlQuery<Guid>(query).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<ContainerCapacityState>> GetCapacityStatesAsync(
        IReadOnlyCollection<Guid> containerGuids,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(containerGuids);

        if (containerGuids.Count == 0)
        {
            return [];
        }

        var guids = containerGuids.ToArray();

        FormattableString query = $"""
        SELECT
            item.guid AS container_guid,
            container.max_mass_value,
            container.max_mass_unit,
            metrics.last_reported_band
        FROM items AS item
        INNER JOIN articles AS article
            ON article.guid = item.article_guid
        LEFT JOIN article_containers AS container
            ON container.article_guid = item.article_guid
        LEFT JOIN item_container_metrics AS metrics
            ON metrics.container_guid = item.guid
        WHERE item.guid = ANY({guids}::uuid[])
          AND article.article_type = {(int)ArticleType.Container};
        """;

        var rows = await context.Database.SqlQuery<CapacityStateRow>(query).ToListAsync(cancellationToken);

        return
        [
            .. rows.Select(r => new ContainerCapacityState(
                r.ContainerGuid,
                MeasurementUnits.ToMass(r.MaxMassValue, (MassUnitType?)r.MaxMassUnit),
                r.LastReportedBand is { } band ? (CapacityBand)band : null))
        ];
    }

    public async Task SetReportedBandsAsync(
        IReadOnlyDictionary<Guid, CapacityBand> bands,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(bands);

        if (bands.Count == 0)
        {
            return;
        }

        var guids = bands.Keys.ToArray();
        var values = bands.Values.Select(b => (short)b).ToArray();

        FormattableString statement = $"""
        UPDATE item_container_metrics AS metrics
        SET last_reported_band = reported.band
        FROM unnest({guids}::uuid[], {values}::smallint[]) AS reported(container_guid, band)
        WHERE metrics.container_guid = reported.container_guid;
        """;

        await context.Database.ExecuteSqlInterpolatedAsync(statement, cancellationToken);
    }

    private sealed record CapacityStateRow(Guid ContainerGuid, double? MaxMassValue, short? MaxMassUnit, short? LastReportedBand);
}
