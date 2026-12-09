using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Articles;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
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

    public async Task<ArticleInventoryDto> GetInventoryInfoByGuidAsync(
        Guid articleGuid,
        IReadOnlyCollection<Guid>? insideItemContainerGuids = null,
        CancellationToken cancellationToken = default)
    {
        // Scoped to given containers: the containers are the query scope, so their direct contents count even when a
        // container is itself lost or sits inside a lost one. Lost items (own status) never count.
        if (insideItemContainerGuids is { Count: > 0 })
        {
            var scoped = insideItemContainerGuids.ToArray();

            var count = await context.Items
                .Where(i => i.ArticleGuid == articleGuid
                    && i.Status == ItemStatus.Active
                    && i.ParentItemContainerGuid != null
                    && scoped.Contains(i.ParentItemContainerGuid.Value))
                .CountAsync(cancellationToken);

            return new ArticleInventoryDto(count);
        }

        // Whole system: exclude items of the article that sit anywhere inside a lost container, as well as lost items.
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
        SELECT COUNT(*)::int AS value
        FROM items AS item
        WHERE item.article_guid = {articleGuid}
          AND item.status = {(short)ItemStatus.Active}
          AND item.guid NOT IN (SELECT guid FROM lost_subtree)
        """;

        var counts = await context.Database
            .SqlQuery<int>(query)
            .ToListAsync(cancellationToken);

        return new ArticleInventoryDto(counts.FirstOrDefault());
    }

    public async Task<ArticleInventoryDto> GetInventoryInfoByGuidWithDescendantsAsync(
        Guid articleGuid,
        IReadOnlyCollection<Guid> insideItemContainerGuids,
        CancellationToken cancellationToken = default)
    {
        // Count the article's items across the given containers and all of their
        // descendant containers, in one recursive query over the live container
        // tree. This replaces the previous approach of resolving every descendant
        // container GUID in the application and round-tripping them back as a
        // large IN list.
        //
        // Distinct guards against duplicate roots seeding the anchor more than
        // once. Only container-typed items are recursed into.
        var containers = insideItemContainerGuids.Distinct().ToArray();

        if (containers.Length == 0)
        {
            return new ArticleInventoryDto(0);
        }

        FormattableString query = $"""
        WITH RECURSIVE container_set AS
        (
            SELECT guid
            FROM items
            WHERE guid = ANY({containers}::uuid[])

            UNION ALL

            SELECT child.guid
            FROM items AS child
            INNER JOIN container_set AS parent
                ON child.parent_item_container_guid = parent.guid
            INNER JOIN articles AS child_article
                ON child_article.guid = child.article_guid
            WHERE child_article.article_type = {(int)ArticleType.Container}
              AND child.status = {(short)ItemStatus.Active}
        )
        SELECT COUNT(*)::int AS value
        FROM items AS item
        INNER JOIN container_set AS cs
            ON cs.guid = item.parent_item_container_guid
        WHERE item.article_guid = {articleGuid}
          AND item.status = {(short)ItemStatus.Active}
        """;

        var counts = await context.Database
            .SqlQuery<int>(query)
            .ToListAsync(cancellationToken);

        return new ArticleInventoryDto(counts.FirstOrDefault());
    }

    public async Task<ArticleInventoryDto> GetInventoryInfoByGuidAtInstantAsync(
        Guid articleGuid,
        DateTimeOffset at,
        IReadOnlyCollection<Guid>? insideItemContainerGuids = null,
        bool includeDescendents = true,
        CancellationToken cancellationToken = default)
    {
        // Count the items of an article as they were located at a specific
        // instant, reconstructed from item_parent_container_history.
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
            SELECT COUNT(*)::int AS value
            FROM item_parent_container_history AS history
            INNER JOIN items AS item
                ON item.guid = history.item_guid
            WHERE item.article_guid = {articleGuid}
              AND history.valid_period @> {at}::timestamptz
              AND history.status = {(short)ItemStatus.Active}
              AND history.item_guid NOT IN (SELECT guid FROM lost_subtree)
            """;

            // ToListAsync executes the SQL as-is; SingleAsync would compose it as
            // a subquery, which is invalid for a trailing/CTE query.
            var allCounts = await context.Database
                .SqlQuery<int>(allQuery)
                .ToListAsync(cancellationToken);

            return new ArticleInventoryDto(allCounts.FirstOrDefault());
        }

        // Distinct guards against duplicate container guids in the input, which
        // would otherwise seed the recursion's anchor more than once and
        // double-count contents.
        var containers = insideItemContainerGuids.Distinct().ToArray();

        FormattableString query = $"""
        WITH RECURSIVE container_set AS
        (
            SELECT guid
            FROM items
            WHERE guid = ANY({containers}::uuid[])

            UNION ALL

            SELECT child.item_guid AS guid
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
              AND child.status = {(short)ItemStatus.Active}
        )
        -- COUNT(*) is safe here too: the non-overlap constraint means at most one
        -- history row per item matches valid_period @> at, and container_set
        -- contains distinct container guids, so no item is double-counted.
        SELECT COUNT(*)::int AS value
        FROM item_parent_container_history AS history
        INNER JOIN items AS item
            ON item.guid = history.item_guid
        INNER JOIN container_set AS cs
            ON cs.guid = history.parent_item_container_guid
        WHERE item.article_guid = {articleGuid}
          AND history.valid_period @> {at}::timestamptz
          AND history.status = {(short)ItemStatus.Active}
        """;

        var itemCounts = await context.Database
            .SqlQuery<int>(query)
            .ToListAsync(cancellationToken);

        return new ArticleInventoryDto(itemCounts.FirstOrDefault());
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
            )
            SELECT COALESCE(SUM(
                CASE WHEN EXISTS (SELECT 1 FROM items AS destination WHERE destination.guid = moviment.to_item_container_guid)
                      AND moviment.to_item_container_guid NOT IN (SELECT guid FROM excluded_containers)
                     THEN moviment.quantity ELSE 0 END
                -
                CASE WHEN EXISTS (SELECT 1 FROM items AS origin WHERE origin.guid = moviment.from_item_container_guid)
                      AND moviment.from_item_container_guid NOT IN (SELECT guid FROM excluded_containers)
                     THEN moviment.quantity ELSE 0 END
            ), 0) AS value
            FROM article_item_events AS moviment
            INNER JOIN events AS event
                ON event.guid = moviment.guid
            WHERE moviment.article_guid = {articleGuid}
              AND moviment.item_guid IS NULL
              AND event.occurred_at <= {upperBound}
            """;

            var allNet = await context.Database
                .SqlQuery<double>(allQuery)
                .ToListAsync(cancellationToken);

            return new ArticleInventoryDto(allNet.FirstOrDefault());
        }

        var containers = insideItemContainerGuids.Distinct().ToArray();

        FormattableString query = $"""
        WITH RECURSIVE container_set AS
        (
            SELECT guid
            FROM items
            WHERE guid = ANY({containers}::uuid[])

            UNION ALL

            SELECT child.guid
            FROM items AS child
            INNER JOIN container_set AS parent
                ON child.parent_item_container_guid = parent.guid
            INNER JOIN articles AS child_article
                ON child_article.guid = child.article_guid
            WHERE {includeDescendents}
              AND child_article.article_type = {(int)ArticleType.Container}
              AND child.status = {(short)ItemStatus.Active}
        )
        SELECT COALESCE(SUM(
            CASE
                WHEN moviment.to_item_container_guid IN (SELECT guid FROM container_set) THEN moviment.quantity
                ELSE 0
            END
            -
            CASE
                WHEN moviment.from_item_container_guid IN (SELECT guid FROM container_set) THEN moviment.quantity
                ELSE 0
            END
        ), 0) AS value
        FROM article_item_events AS moviment
        INNER JOIN events AS event
            ON event.guid = moviment.guid
        WHERE moviment.article_guid = {articleGuid}
          AND moviment.item_guid IS NULL
          AND event.occurred_at <= {upperBound}
        """;

        var net = await context.Database
            .SqlQuery<double>(query)
            .ToListAsync(cancellationToken);

        return new ArticleInventoryDto(net.FirstOrDefault());
    }
}
