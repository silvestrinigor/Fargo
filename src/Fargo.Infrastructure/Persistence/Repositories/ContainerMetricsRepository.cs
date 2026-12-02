using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Articles;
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

    public async Task RecalculateAsync(
        IReadOnlyCollection<Guid> containerGuids,
        DateTimeOffset calculatedAt,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(containerGuids);

        var figures = await ContainerMetricsCalculator.CalculateAsync(context, containerGuids, cancellationToken);

        await ContainerMetricsCalculator.StoreAsync(context, figures, calculatedAt, cancellationToken);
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
}
