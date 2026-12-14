using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Articles;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class ArticleRepository(FargoDbContext context) : IArticleRepository, IArticleQueryRepository
{
    public Task<Article?> GetByGuidAsync(Guid entityGuid, CancellationToken cancellationToken = default)
    {
        return context.Articles
        .Include(article => article.Variation)
        .Include(article => article.Pack)
        .Include(article => article.KitComponents)
        .Include(article => article.Container)
            .ThenInclude(container => container!.AllowedArticles)
        .Include(article => article.Dimension)
        .Include(article => article.Partitions)
        .AsSplitQuery()
        .SingleOrDefaultAsync(article => article.Guid == entityGuid, cancellationToken);
    }

    public Task<bool> HasItemsAssociatedAsync(Guid articleGuid, CancellationToken cancellationToken = default)
    {
        return context.Items
        .AnyAsync(item => item.ArticleGuid == articleGuid, cancellationToken);
    }

    public Task<bool> IsDependencyOfAnotherArticleAsync(Guid articleGuid, CancellationToken cancellationToken = default)
    {
        return context.Articles
        .AnyAsync(a =>
            (a.Variation != null && a.Variation.FromArticleGuid == articleGuid)
            || (a.Pack != null && a.Pack.FromArticleGuid == articleGuid)
            || a.KitComponents.Any(c => c.FromArticleGuid == articleGuid),
            cancellationToken);
    }

    public Task<bool> ExistsByExternalIdAsync(ExternalId externalId, CancellationToken cancellationToken = default)
    {
        return context.Articles
        .AnyAsync(a => a.ExternalId == externalId, cancellationToken);
    }

    public void Add(Article article)
    {
        context.Articles.Add(article);
    }

    public void Remove(Article article)
    {
        context.Articles.Remove(article);
    }

    public async Task<ArticleDto?> GetInfoByGuidAsync(
        Guid articleGuid,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default)
    {
        var articleQueryFiltered = ApplyPartitionFilter(
            context.Articles.AsNoTracking(),
            childOfAnyOfThesePartitions);

        var article = await articleQueryFiltered
        .Where(article => article.Guid == articleGuid)
        .AsSplitQuery()
        .Select(ArticleDtoMapping.Projection)
        .SingleOrDefaultAsync(cancellationToken);

        return article;
    }

    public Task<ArticleDto?> GetInfoByExternalIdAsync(
        ExternalId externalId,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default)
    {
        var articleQueryFiltered = ApplyPartitionFilter(
            context.Articles.AsNoTracking(),
            childOfAnyOfThesePartitions);

        var articleTask = articleQueryFiltered
            .Where(a => a.ExternalId == externalId)
            .AsSplitQuery()
            .Select(ArticleDtoMapping.Projection)
            .SingleOrDefaultAsync(cancellationToken);

        return articleTask;
    }

    // Whitelist of fields an article list may be sorted by, mapping each
    // query-string name to its key selector. Only scalar columns the database can
    // order by are included; requesting anything else is rejected with 400.
    private static readonly Sort DefaultSort = new("name", SortDirection.Ascending);

    private static readonly IReadOnlyDictionary<string, Expression<Func<Article, object?>>> ArticleSortFields =
        new Dictionary<string, Expression<Func<Article, object?>>>
        {
            ["guid"] = a => a.Guid,
            ["name"] = a => a.Name,
            ["description"] = a => a.Description,
            ["type"] = a => a.ArticleType,
            ["trackingmode"] = a => a.TrackingMode,
        };

    public async Task<PagedResult<ArticleDto>> GetManyInfoOrderedByGuidAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Sort? sort = null,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        var articleQueryFiltered = ApplyPartitionFilter(
            context.Articles.AsNoTracking(),
            childOfAnyOfThesePartitions);

        articleQueryFiltered = ApplySearch(articleQueryFiltered, search);

        var totalCount = await articleQueryFiltered.CountAsync(cancellationToken);

        var articles = await articleQueryFiltered
            .ApplySort(sort, ArticleSortFields, DefaultSort, a => a.Guid)
            .WithPagination(pagination)
            .AsSplitQuery()
            .Select(ArticleDtoMapping.Projection)
            .ToListAsync(cancellationToken);

        return new PagedResult<ArticleDto>(
            articles,
            totalCount,
            pagination.Page.Value,
            pagination.Limit.Value,
            sort ?? DefaultSort);
    }

    // Case-insensitive substring match on the article's name or description via
    // PostgreSQL ILIKE. The term's LIKE wildcards are escaped so a literal '%' or
    // '_' in the search text matches itself rather than acting as a wildcard.
    private static IQueryable<Article> ApplySearch(IQueryable<Article> query, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return query;
        }

        var pattern = $"%{SearchPattern.Escape(search.Trim())}%";

        return query.Where(a =>
            EF.Functions.ILike((string)a.Name, pattern, SearchPattern.EscapeChar)
            || EF.Functions.ILike((string)a.Description, pattern, SearchPattern.EscapeChar));
    }

    private static IQueryable<Article> ApplyPartitionFilter(
        IQueryable<Article> query,
        IReadOnlyCollection<Guid>? partitionGuids)
        => query.WherePartitionAccessible(
            partitionGuids,
            article => article.Partitions,
            partition => partition.PartitionGuid);

    // The two figures of an entity-tracked inventory query: what counts as active stock and what counts as lost.
    private sealed record StockCounts(int Active, int Lost);

    public async Task<ArticleInventoryDto> GetInventoryInfoByGuidAsync(
        Guid articleGuid,
        IReadOnlyCollection<Guid>? insideItemContainerGuids = null,
        CancellationToken cancellationToken = default)
    {
        // Scoped to given containers: the containers are the query scope, so their direct contents count even when a
        // container is itself lost or sits inside a lost one. An item counts as lost by its own status only, because
        // nothing sits below the scope here.
        if (insideItemContainerGuids is { Count: > 0 })
        {
            var scoped = insideItemContainerGuids.ToArray();

            var direct = context.Items
                .Where(i => i.ArticleGuid == articleGuid
                    && i.ParentItemContainerGuid != null
                    && scoped.Contains(i.ParentItemContainerGuid.Value));

            var count = await direct.CountAsync(i => i.Status == ItemStatus.Active, cancellationToken);
            var lost = await direct.CountAsync(i => i.Status == ItemStatus.Lost, cancellationToken);

            return new ArticleInventoryDto(count, lost);
        }

        // Whole system: items of the article that sit anywhere inside a lost container are lost, as are lost items.
        // lost_subtree walks down from every lost container through all of its descendants, so a nested active
        // container inside a lost one is excluded with everything under it.
        FormattableString query = $"""
        WITH RECURSIVE lost_subtree AS
        (
            SELECT child.guid
            FROM items AS child
            INNER JOIN items AS lost
                ON lost.guid = child.parent_item_container_guid
            WHERE lost.status = {(short)ItemStatus.Lost}

            UNION ALL

            SELECT descendant.guid
            FROM items AS descendant
            INNER JOIN lost_subtree AS ancestor
                ON descendant.parent_item_container_guid = ancestor.guid
        )
        SELECT
            (COUNT(*) FILTER (WHERE item.status = {(short)ItemStatus.Active} AND item.guid NOT IN (SELECT guid FROM lost_subtree)))::int AS active,
            (COUNT(*) FILTER (WHERE item.status = {(short)ItemStatus.Lost}
                OR (item.status = {(short)ItemStatus.Active} AND item.guid IN (SELECT guid FROM lost_subtree))))::int AS lost
        FROM items AS item
        WHERE item.article_guid = {articleGuid}
        """;

        var counts = await context.Database
            .SqlQuery<StockCounts>(query)
            .ToListAsync(cancellationToken);

        return ToDto(counts.FirstOrDefault());
    }

    private static ArticleInventoryDto ToDto(StockCounts? counts)
        => new(counts?.Active ?? 0, counts?.Lost ?? 0);

    public async Task<ArticleInventoryDto> GetInventoryInfoByGuidWithDescendantsAsync(
        Guid articleGuid,
        IReadOnlyCollection<Guid> insideItemContainerGuids,
        CancellationToken cancellationToken = default)
    {
        // Count the article's items across the given containers and all of their
        // descendant containers, in one recursive query over the live container
        // tree.
        //
        // Distinct guards against duplicate roots seeding the anchor more than
        // once. Only container-typed items are recursed into. The walk carries
        // whether a node is lost relative to the scope: a container below the scope
        // that is lost, or sits inside one, makes everything directly in it lost.
        // The scope itself and what is above it are not considered.
        var containers = insideItemContainerGuids.Distinct().ToArray();

        if (containers.Length == 0)
        {
            return new ArticleInventoryDto(0, 0);
        }

        FormattableString query = $"""
        WITH RECURSIVE container_set AS
        (
            SELECT guid, false AS in_lost
            FROM items
            WHERE guid = ANY({containers}::uuid[])

            UNION ALL

            SELECT child.guid, parent.in_lost OR child.status = {(short)ItemStatus.Lost}
            FROM items AS child
            INNER JOIN container_set AS parent
                ON child.parent_item_container_guid = parent.guid
            INNER JOIN articles AS child_article
                ON child_article.guid = child.article_guid
            WHERE child_article.article_type = {(int)ArticleType.Container}
              AND child.status <> {(short)ItemStatus.Consumed}
        )
        SELECT
            (COUNT(*) FILTER (WHERE item.status = {(short)ItemStatus.Active} AND NOT cs.in_lost))::int AS active,
            (COUNT(*) FILTER (WHERE item.status = {(short)ItemStatus.Lost}
                OR (item.status = {(short)ItemStatus.Active} AND cs.in_lost)))::int AS lost
        FROM items AS item
        INNER JOIN container_set AS cs
            ON cs.guid = item.parent_item_container_guid
        WHERE item.article_guid = {articleGuid}
        """;

        var counts = await context.Database
            .SqlQuery<StockCounts>(query)
            .ToListAsync(cancellationToken);

        return ToDto(counts.FirstOrDefault());
    }

    public async Task<ArticleInventoryDto> GetInventoryInfoByGuidAtInstantAsync(
        Guid articleGuid,
        DateTimeOffset at,
        IReadOnlyCollection<Guid>? insideItemContainerGuids = null,
        bool includeDescendents = true,
        CancellationToken cancellationToken = default)
    {
        // Count the items of an article as they were located at a specific
        // instant, reconstructed from item_parent_container_history, with the
        // status each item and container had at that instant.
        //
        // When no containers are given, every item of the article that had a
        // containment record covering the instant is counted (i.e. existed then).
        //
        // When containers are given, the "container set" is those containers plus
        // (when descendants are included) every descendant container nested in
        // them at the instant. Items of the article whose historical parent at the
        // instant is in that set are counted. Only container-typed items are
        // recursed into, mirroring the live descendant walk.
        if (insideItemContainerGuids is not { Count: > 0 })
        {
            FormattableString allQuery = $"""
            -- lost_subtree is every item that sat anywhere inside a container whose own status at the instant was
            -- Lost, walked down through all descendants using the containment as it was at the instant.
            WITH RECURSIVE lost_subtree AS
            (
                SELECT child.item_guid AS guid
                FROM item_parent_container_history AS child
                INNER JOIN item_parent_container_history AS lost
                    ON lost.item_guid = child.parent_item_container_guid
                   AND lost.valid_period @> {at}::timestamptz
                WHERE child.valid_period @> {at}::timestamptz
                  AND lost.status = {(short)ItemStatus.Lost}

                UNION ALL

                SELECT descendant.item_guid AS guid
                FROM item_parent_container_history AS descendant
                INNER JOIN lost_subtree AS ancestor
                    ON descendant.parent_item_container_guid = ancestor.guid
                WHERE descendant.valid_period @> {at}::timestamptz
            )
            -- COUNT(*) is safe (not COUNT(DISTINCT item_guid)): the non-overlap
            -- exclusion constraint guarantees at most one history row per item
            -- satisfies valid_period @> at, so each item is counted exactly once.
            SELECT
                (COUNT(*) FILTER (WHERE history.status = {(short)ItemStatus.Active}
                    AND history.item_guid NOT IN (SELECT guid FROM lost_subtree)))::int AS active,
                (COUNT(*) FILTER (WHERE history.status = {(short)ItemStatus.Lost}
                    OR (history.status = {(short)ItemStatus.Active}
                        AND history.item_guid IN (SELECT guid FROM lost_subtree))))::int AS lost
            FROM item_parent_container_history AS history
            INNER JOIN items AS item
                ON item.guid = history.item_guid
            WHERE item.article_guid = {articleGuid}
              AND history.valid_period @> {at}::timestamptz
            """;

            // ToListAsync executes the SQL as-is; SingleAsync would compose it as
            // a subquery, which is invalid for a trailing/CTE query.
            var allCounts = await context.Database
                .SqlQuery<StockCounts>(allQuery)
                .ToListAsync(cancellationToken);

            return ToDto(allCounts.FirstOrDefault());
        }

        // Distinct guards against duplicate container guids in the input, which
        // would otherwise seed the recursion's anchor more than once and
        // double-count contents.
        var containers = insideItemContainerGuids.Distinct().ToArray();

        FormattableString query = $"""
        WITH RECURSIVE container_set AS
        (
            SELECT guid, false AS in_lost
            FROM items
            WHERE guid = ANY({containers}::uuid[])

            UNION ALL

            SELECT child.item_guid AS guid, parent.in_lost OR child.status = {(short)ItemStatus.Lost}
            FROM container_set AS parent
            INNER JOIN item_parent_container_history AS child
                ON child.parent_item_container_guid = parent.guid
               AND child.valid_period @> {at}::timestamptz
            INNER JOIN items AS child_item
                ON child_item.guid = child.item_guid
            INNER JOIN articles AS child_article
                ON child_article.guid = child_item.article_guid
            WHERE {includeDescendents}
              AND child_article.article_type = {(int)ArticleType.Container}
              AND child.status <> {(short)ItemStatus.Consumed}
        )
        -- COUNT(*) is safe here too: the non-overlap constraint means at most one
        -- history row per item matches valid_period @> at, and container_set
        -- contains distinct container guids, so no item is double-counted.
        SELECT
            (COUNT(*) FILTER (WHERE history.status = {(short)ItemStatus.Active} AND NOT cs.in_lost))::int AS active,
            (COUNT(*) FILTER (WHERE history.status = {(short)ItemStatus.Lost}
                OR (history.status = {(short)ItemStatus.Active} AND cs.in_lost)))::int AS lost
        FROM item_parent_container_history AS history
        INNER JOIN items AS item
            ON item.guid = history.item_guid
        INNER JOIN container_set AS cs
            ON cs.guid = history.parent_item_container_guid
        WHERE item.article_guid = {articleGuid}
          AND history.valid_period @> {at}::timestamptz
        """;

        var itemCounts = await context.Database
            .SqlQuery<StockCounts>(query)
            .ToListAsync(cancellationToken);

        return ToDto(itemCounts.FirstOrDefault());
    }

    public Task<bool> ExistByGuidAsync(Guid articleGuid, IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null, CancellationToken cancellationToken = default)
    {
        var queryFiltered = ApplyPartitionFilter(
            context.Articles.AsNoTracking(),
            childOfAnyOfThesePartitions);

        var articleTask = queryFiltered
            .Where(x => x.Guid == articleGuid)
            .AnyAsync(cancellationToken);

        return articleTask;
    }

    public async Task<ArticleTrackingMode?> GetTrackingModeByGuidAsync(
        Guid articleGuid,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default)
    {
        var queryFiltered = ApplyPartitionFilter(
            context.Articles.AsNoTracking(),
            childOfAnyOfThesePartitions);

        var modes = await queryFiltered
            .Where(a => a.Guid == articleGuid)
            .Select(a => (ArticleTrackingMode?)a.TrackingMode)
            .ToListAsync(cancellationToken);

        return modes.FirstOrDefault();
    }

    // The two figures of an event-tracked inventory query.
    private sealed record StockQuantities(double Active, double Lost);

    public async Task<ArticleInventoryDto> GetEventInventoryInfoByGuidAsync(
        Guid articleGuid,
        IReadOnlyCollection<Guid>? insideItemContainerGuids = null,
        bool includeDescendents = true,
        DateTimeOffset? at = null,
        CancellationToken cancellationToken = default)
    {
        // A null upper bound means "all events"; coalesce to the maximum instant
        // so the SQL statement treats both cases uniformly.
        var upperBound = at ?? DateTimeOffset.MaxValue;

        // The lost figure is the lost balance (Lost minus Found quantities) of every container counted, plus the net
        // stock of the containers that are lost relative to the scope, because everything inside a lost container
        // counts as lost. The net already leaves out what a Lost event took out, which the balance adds back.
        if (insideItemContainerGuids is not { Count: > 0 })
        {
            // No container filter: the net stock of the article across the whole
            // system is the quantity that entered containers minus the quantity
            // that left them. A transfer between two containers contributes +q
            // (destination) and -q (origin) and so nets to zero, leaving creations
            // and deletions. Event-tracked stock always lives in a container, and the
            // stock inside a container that was deleted is out of the system, so only
            // containers that still exist count.
            FormattableString allQuery = $"""
            -- excluded_containers is every lost container and everything nested under it, so event stock sitting
            -- inside a lost subtree counts as lost and drops out of the active net.
            WITH RECURSIVE excluded_containers AS
            (
                SELECT guid FROM items WHERE status = {(short)ItemStatus.Lost}

                UNION ALL

                SELECT descendant.guid
                FROM items AS descendant
                INNER JOIN excluded_containers AS ancestor
                    ON descendant.parent_item_container_guid = ancestor.guid
            ),
            moves AS
            (
                SELECT
                    moviment.quantity,
                    moviment.article_item_event_type AS kind,
                    EXISTS (SELECT 1 FROM items AS destination WHERE destination.guid = moviment.to_item_container_guid) AS to_exists,
                    EXISTS (SELECT 1 FROM items AS origin WHERE origin.guid = moviment.from_item_container_guid) AS from_exists,
                    moviment.to_item_container_guid IN (SELECT guid FROM excluded_containers) AS to_excluded,
                    moviment.from_item_container_guid IN (SELECT guid FROM excluded_containers) AS from_excluded
                FROM article_item_events AS moviment
                INNER JOIN events AS event
                    ON event.guid = moviment.guid
                WHERE moviment.article_guid = {articleGuid}
                  AND moviment.item_guid IS NULL
                  AND event.occurred_at <= {upperBound}
            )
            SELECT
                COALESCE(SUM(
                    CASE WHEN to_exists AND NOT COALESCE(to_excluded, false) THEN quantity ELSE 0 END
                    -
                    CASE WHEN from_exists AND NOT COALESCE(from_excluded, false) THEN quantity ELSE 0 END
                ), 0) AS active,
                COALESCE(SUM(
                    CASE WHEN kind = {(short)ArticleItemEventType.Lost} AND from_exists THEN quantity ELSE 0 END
                    -
                    CASE WHEN kind = {(short)ArticleItemEventType.Found} AND to_exists THEN quantity ELSE 0 END
                    +
                    CASE WHEN to_exists AND COALESCE(to_excluded, false) THEN quantity ELSE 0 END
                    -
                    CASE WHEN from_exists AND COALESCE(from_excluded, false) THEN quantity ELSE 0 END
                ), 0) AS lost
            FROM moves
            """;

            var allNet = await context.Database
                .SqlQuery<StockQuantities>(allQuery)
                .ToListAsync(cancellationToken);

            return new ArticleInventoryDto(allNet.FirstOrDefault()?.Active ?? 0, allNet.FirstOrDefault()?.Lost ?? 0);
        }

        var containers = insideItemContainerGuids.Distinct().ToArray();

        // container_set carries whether a container is lost relative to the scope: below the scope, a lost container or
        // one inside it. The scope itself and what is above it are not considered.
        FormattableString query = $"""
        WITH RECURSIVE container_set AS
        (
            SELECT guid, false AS in_lost
            FROM items
            WHERE guid = ANY({containers}::uuid[])

            UNION ALL

            SELECT child.guid, parent.in_lost OR child.status = {(short)ItemStatus.Lost}
            FROM items AS child
            INNER JOIN container_set AS parent
                ON child.parent_item_container_guid = parent.guid
            INNER JOIN articles AS child_article
                ON child_article.guid = child.article_guid
            WHERE {includeDescendents}
              AND child_article.article_type = {(int)ArticleType.Container}
              AND child.status <> {(short)ItemStatus.Consumed}
        ),
        moves AS
        (
            SELECT
                moviment.quantity,
                moviment.article_item_event_type AS kind,
                destination.guid IS NOT NULL AS to_in_set,
                COALESCE(destination.in_lost, false) AS to_lost,
                origin.guid IS NOT NULL AS from_in_set,
                COALESCE(origin.in_lost, false) AS from_lost
            FROM article_item_events AS moviment
            INNER JOIN events AS event
                ON event.guid = moviment.guid
            LEFT JOIN (SELECT DISTINCT guid, in_lost FROM container_set) AS destination
                ON destination.guid = moviment.to_item_container_guid
            LEFT JOIN (SELECT DISTINCT guid, in_lost FROM container_set) AS origin
                ON origin.guid = moviment.from_item_container_guid
            WHERE moviment.article_guid = {articleGuid}
              AND moviment.item_guid IS NULL
              AND event.occurred_at <= {upperBound}
        )
        SELECT
            COALESCE(SUM(
                CASE WHEN to_in_set AND NOT to_lost THEN quantity ELSE 0 END
                -
                CASE WHEN from_in_set AND NOT from_lost THEN quantity ELSE 0 END
            ), 0) AS active,
            COALESCE(SUM(
                CASE WHEN kind = {(short)ArticleItemEventType.Lost} AND from_in_set THEN quantity ELSE 0 END
                -
                CASE WHEN kind = {(short)ArticleItemEventType.Found} AND to_in_set THEN quantity ELSE 0 END
                +
                CASE WHEN to_in_set AND to_lost THEN quantity ELSE 0 END
                -
                CASE WHEN from_in_set AND from_lost THEN quantity ELSE 0 END
            ), 0) AS lost
        FROM moves
        """;

        var net = await context.Database
            .SqlQuery<StockQuantities>(query)
            .ToListAsync(cancellationToken);

        return new ArticleInventoryDto(net.FirstOrDefault()?.Active ?? 0, net.FirstOrDefault()?.Lost ?? 0);
    }
}
