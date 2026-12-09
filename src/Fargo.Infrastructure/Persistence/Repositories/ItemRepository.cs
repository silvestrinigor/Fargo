using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class ItemRepository(FargoDbContext context) : IItemRepository, IItemQueryRepository
{
    public Task<Item?> GetByGuidAsync(Guid itemGuid, CancellationToken cancellationToken = default)
    {
        return context.Items
        .Include(item => item.Article)
        .Include(item => item.Partitions)
        .Include(item => item.ParentItemContainer)
            .ThenInclude(parent => parent!.Article)
                .ThenInclude(article => article.Container)
                    .ThenInclude(container => container!.AllowedArticles)
        .AsSplitQuery()
        .SingleOrDefaultAsync(item => item.Guid == itemGuid, cancellationToken);
    }

    public Task<int> CountDirectChildrenByArticleAsync(
        Guid itemContainerGuid,
        Guid articleGuid,
        CancellationToken cancellationToken = default)
    {
        // Lost items do not count against the container's allowed-article limit.
        return context.Items
        .Where(item =>
            item.ParentItemContainerGuid == itemContainerGuid &&
            item.ArticleGuid == articleGuid &&
            item.Status == ItemStatus.Active)
        .CountAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<Guid>> GetContainedDescendantGuidsAsync(
        Guid itemContainerGuid,
        bool includeRoot = true,
        CancellationToken cancellationToken = default)
    {
        FormattableString query = $"""
        WITH RECURSIVE item_tree AS
        (
            SELECT
                item.guid,
                item.parent_item_container_guid,
                item.article_guid
            FROM items AS item
            INNER JOIN articles AS article
                ON article.guid = item.article_guid
            WHERE item.guid = {itemContainerGuid}
            AND article.article_type = {(int)ArticleType.Container}

            UNION ALL

            SELECT
                child.guid,
                child.parent_item_container_guid,
                child.article_guid
            FROM items AS child
            INNER JOIN item_tree AS parent
                ON child.parent_item_container_guid = parent.guid
        )
        SELECT guid
        FROM item_tree;
        """;

        var guids = await context.Database
            .SqlQuery<Guid>(query)
            .ToListAsync(cancellationToken);

        if (!includeRoot)
        {
            guids.Remove(itemContainerGuid);
        }

        return guids;
    }

    // Single global key: a cycle can span containers whose only shared node is along their paths, so a
    // per-container key cannot reliably serialize the conflicting moves. Cheap in practice, because the caller
    // takes the lock only when moving a (non-fixed) container item; leaf-item moves never contend.
    private const long ContainmentLockKey = 0x_7A60_C017_A10C_1701;

    // The class key of the two-key advisory lock form, with the container guid hashed as the second key, so it never
    // collides with ContainmentLockKey (single-key form). Two containers with the same hash only wait for each other.
    private const int ContainerCapacityLockClass = 0x7A60_CA9A;

    public async Task AcquireContainerCapacityLockAsync(Guid itemContainerGuid, CancellationToken cancellationToken = default)
    {
        // Transaction-scoped: released when the surrounding transaction ends, so callers are transactional commands.
        FormattableString query = $"SELECT pg_advisory_xact_lock({ContainerCapacityLockClass}, hashtext({itemContainerGuid}::text))";

        await context.Database.ExecuteSqlInterpolatedAsync(query, cancellationToken);
    }

    public async Task<ContentsMass> GetContentsMassAsync(
        Guid itemContainerGuid,
        bool includeDescendants,
        CancellationToken cancellationToken = default)
    {
        var contents = await ReadContainerContentsAsync(itemContainerGuid, includeDescendants, cancellationToken);

        return contents?.Mass ?? ContentsMass.Zero;
    }

    public async Task<ContentsVolume> GetDirectContentsVolumeAsync(
        Guid itemContainerGuid,
        CancellationToken cancellationToken = default)
    {
        var contents = await ReadContainerContentsAsync(itemContainerGuid, includeDescendants: false, cancellationToken);

        return contents?.DirectVolume ?? ContentsVolume.Zero;
    }

    public Task<ContainerContents?> GetContainerContentsAsync(
        Guid itemContainerGuid,
        CancellationToken cancellationToken = default)
        => ReadContainerContentsAsync(itemContainerGuid, includeDescendants: true, cancellationToken);

    // Adds up the stored figure of the container and, with descendants, of every container inside it. A container whose
    // figure is missing or marked for recalculation is calculated here instead, so the result reflects every committed
    // change without waiting for the recalculation.
    private async Task<ContainerContents?> ReadContainerContentsAsync(
        Guid itemContainerGuid,
        bool includeDescendants,
        CancellationToken cancellationToken)
    {
        FormattableString query = $"""
        -- in_lost is true for a container below the scope that is lost or sits inside a lost one: what is directly in it
        -- counts as lost. The scope itself, and what is above it, is not considered.
        WITH RECURSIVE container_set AS
        (
            SELECT item.guid, false AS in_lost
            FROM items AS item
            INNER JOIN articles AS article
                ON article.guid = item.article_guid
            WHERE item.guid = {itemContainerGuid}
              AND article.article_type = {(int)ArticleType.Container}

            UNION ALL

            SELECT child.guid, parent.in_lost OR child.status = {(short)ItemStatus.Lost}
            FROM items AS child
            INNER JOIN container_set AS parent
                ON child.parent_item_container_guid = parent.guid
            INNER JOIN articles AS child_article
                ON child_article.guid = child.article_guid
            WHERE {includeDescendants}
              AND child_article.article_type = {(int)ArticleType.Container}
        )
        SELECT
            member.guid AS container_guid,
            metrics.direct_contained_mass_in_grams,
            metrics.unknown_mass_count,
            metrics.direct_contained_volume_in_cubic_millimeters,
            metrics.unknown_volume_count,
            metrics.direct_lost_mass_in_grams,
            metrics.direct_lost_volume_in_cubic_millimeters,
            member.in_lost,
            metrics.calculated_at,
            (metrics.container_guid IS NULL
                OR EXISTS (SELECT 1 FROM item_container_metrics_dirty AS mark WHERE mark.container_guid = member.guid)) AS is_stale,
            clock_timestamp() AS read_at
        FROM container_set AS member
        LEFT JOIN item_container_metrics AS metrics
            ON metrics.container_guid = member.guid;
        """;

        var rows = await context.Database.SqlQuery<StoredContainerFigure>(query).ToListAsync(cancellationToken);

        if (rows.Count == 0)
        {
            return null;
        }

        var stale = rows.Where(r => r.IsStale).Select(r => r.ContainerGuid).ToList();

        var fresh = (await ContainerMetricsCalculator.CalculateAsync(context, stale, cancellationToken))
            .ToDictionary(f => f.ContainerGuid);

        double grams = 0;
        double lostGrams = 0;
        double rootLostCubicMillimeters = 0;
        var unknown = 0;
        double rootCubicMillimeters = 0;
        var rootUnknownVolume = 0;
        var calculatedAt = DateTimeOffset.MaxValue;

        foreach (var row in rows)
        {
            if (row.IsStale)
            {
                // A container deleted since the first statement has no fresh figure and counts as empty.
                if (fresh.TryGetValue(row.ContainerGuid, out var figure))
                {
                    AddMass(row.InLost, figure.DirectContainedMassInGrams, figure.UnknownMassCount, figure.DirectLostMassInGrams);

                    if (row.ContainerGuid == itemContainerGuid)
                    {
                        rootCubicMillimeters = figure.DirectContainedVolumeInCubicMillimeters;
                        rootUnknownVolume = figure.UnknownVolumeCount;
                        rootLostCubicMillimeters = figure.DirectLostVolumeInCubicMillimeters;
                    }
                }

                calculatedAt = DateTimeOffset.Compare(row.ReadAt, calculatedAt) < 0 ? row.ReadAt : calculatedAt;
            }
            else
            {
                AddMass(row.InLost, row.DirectContainedMassInGrams ?? 0, row.UnknownMassCount ?? 0, row.DirectLostMassInGrams ?? 0);

                if (row.ContainerGuid == itemContainerGuid)
                {
                    rootCubicMillimeters = row.DirectContainedVolumeInCubicMillimeters ?? 0;
                    rootUnknownVolume = row.UnknownVolumeCount ?? 0;
                    rootLostCubicMillimeters = row.DirectLostVolumeInCubicMillimeters ?? 0;
                }

                calculatedAt = row.CalculatedAt is { } at && at < calculatedAt ? at : calculatedAt;
            }
        }

        // The volume of what is directly inside the container itself: what is inside a nested one stands in it.
        return new ContainerContents(
            new ContentsMass(UnitsNet.Mass.FromGrams(grams), unknown),
            new ContentsVolume(UnitsNet.Volume.FromCubicMillimeters(rootCubicMillimeters), rootUnknownVolume),
            calculatedAt,
            UnitsNet.Mass.FromGrams(lostGrams),
            UnitsNet.Volume.FromCubicMillimeters(rootLostCubicMillimeters));

        // Below a lost container everything counts as lost, active or not; elsewhere only the lost part does.
        void AddMass(bool inLost, double active, int unknownCount, double lost)
        {
            if (inLost)
            {
                lostGrams += active + lost;
            }
            else
            {
                grams += active;
                unknown += unknownCount;
                lostGrams += lost;
            }
        }
    }

    private sealed record StoredContainerFigure(
        Guid ContainerGuid,
        double? DirectContainedMassInGrams,
        int? UnknownMassCount,
        double? DirectContainedVolumeInCubicMillimeters,
        int? UnknownVolumeCount,
        double? DirectLostMassInGrams,
        double? DirectLostVolumeInCubicMillimeters,
        bool InLost,
        DateTimeOffset? CalculatedAt,
        bool IsStale,
        DateTimeOffset ReadAt);

    public async Task<IReadOnlyList<Item>> TakeExpiredAsync(
        DateTimeOffset now,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        // The rows are locked by the select, and loaded as tracked entities by the second statement. SKIP LOCKED: an item
        // another instance is reporting is left to it.
        // A lost item keeps its container and can still expire, so it is included; only its status differs. A consumed
        // item is not stock and does not expire, so it is excluded.
        FormattableString query = $"""
        SELECT item.guid
        FROM items AS item
        WHERE item.expires_at <= {now}
          AND item.expired_notified_at IS NULL
          AND item.status <> {(short)ItemStatus.Consumed}
        ORDER BY item.expires_at, item.guid
        LIMIT {batchSize}
        FOR UPDATE SKIP LOCKED;
        """;

        var guids = await context.Database.SqlQuery<Guid>(query).ToListAsync(cancellationToken);

        return await context.Items
            .Where(i => guids.Contains(i.Guid))
            .OrderBy(i => i.ExpiresAt)
            .ToListAsync(cancellationToken);
    }

    public async Task AcquireContainmentLockAsync(CancellationToken cancellationToken = default)
    {
        // Transaction-scoped advisory lock: released when the surrounding transaction ends, so it must run
        // inside one (the item-update command runs under the transactional unit-of-work
        // decorator); otherwise it would release after this statement.
        FormattableString query = $"SELECT pg_advisory_xact_lock({ContainmentLockKey})";

        await context.Database.ExecuteSqlInterpolatedAsync(query, cancellationToken);
    }

    public async Task<IReadOnlyCollection<ContainedItem>> GetContainedItemsAsync(
        Guid itemContainerGuid,
        CancellationToken cancellationToken = default)
    {
        FormattableString query = $"""
        WITH RECURSIVE item_tree AS
        (
            SELECT child.guid AS item_guid, child.article_guid, child.parent_item_container_guid AS parent_item_guid, child.status AS status
            FROM items AS child
            WHERE child.parent_item_container_guid = {itemContainerGuid}

            UNION ALL

            SELECT child.guid AS item_guid, child.article_guid, child.parent_item_container_guid AS parent_item_guid, child.status AS status
            FROM items AS child
            INNER JOIN item_tree AS parent
                ON child.parent_item_container_guid = parent.item_guid
        )
        SELECT item_guid, article_guid, parent_item_guid, status
        FROM item_tree;
        """;

        return await context.Database
            .SqlQuery<ContainedItem>(query)
            .ToListAsync(cancellationToken);
    }

    public async Task<double> GetEventNetQuantityAsync(
        Guid articleGuid,
        Guid itemContainerGuid,
        CancellationToken cancellationToken = default)
    {
        // The direction of every event decides, not its type: what enters the container counts, what leaves it does
        // not, so Consumed and Produced need no special case.
        FormattableString query = $"""
        SELECT COALESCE(SUM(
            CASE WHEN moviment.to_item_container_guid = {itemContainerGuid} THEN moviment.quantity ELSE 0 END
            -
            CASE WHEN moviment.from_item_container_guid = {itemContainerGuid} THEN moviment.quantity ELSE 0 END
        ), 0)::double precision AS "Value"
        FROM article_item_events AS moviment
        WHERE moviment.article_guid = {articleGuid}
        """;

        return await context.Database.SqlQuery<double>(query).SingleAsync(cancellationToken);
    }

    // The class key of the two-key advisory lock form, with the article and the container hashed together as the second
    // key, so it never collides with the other lock key spaces.
    private const int ArticleStockInContainerLockClass = 0x5EC0_A55E;

    public async Task AcquireArticleStockInContainerLockAsync(
        Guid articleGuid,
        Guid itemContainerGuid,
        CancellationToken cancellationToken = default)
    {
        // Transaction-scoped: released when the surrounding transaction ends, so callers are transactional commands.
        FormattableString query = $"SELECT pg_advisory_xact_lock({ArticleStockInContainerLockClass}, hashtext({articleGuid}::text || {itemContainerGuid}::text))";

        await context.Database.ExecuteSqlInterpolatedAsync(query, cancellationToken);
    }

    public async Task<IReadOnlyList<Item>> GetAssemblableItemsAsync(
        Guid articleGuid,
        Guid itemContainerGuid,
        int count,
        CancellationToken cancellationToken = default)
    {
        return await context.Items
            .Include(item => item.Article)
            .Where(item =>
                item.ArticleGuid == articleGuid &&
                item.ParentItemContainerGuid == itemContainerGuid &&
                item.Status == ItemStatus.Active &&
                !item.IsFixed &&
                (item.Article.ArticleType != ArticleType.Container ||
                    !context.Items.Any(child => child.ParentItemContainerGuid == item.Guid)))
            .OrderBy(item => item.ExpiresAt == null)
            .ThenBy(item => item.ExpiresAt)
            .ThenBy(item => item.Guid)
            .Take(count)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Item>> GetConsumedComponentsAsync(
        Guid kitItemGuid,
        CancellationToken cancellationToken = default)
    {
        return await context.Items
            .Include(item => item.Article)
            .Where(item => item.ParentItemContainerGuid == kitItemGuid && item.Status == ItemStatus.Consumed)
            .OrderBy(item => item.Guid)
            .ToListAsync(cancellationToken);
    }
    public void Add(Item item) => context.Items.Add(item);

    public void Remove(Item item) => context.Items.Remove(item);

    public async Task<IReadOnlySet<Guid>> GetGuidsInsideLostContainerAsync(
        IReadOnlyCollection<Guid> itemGuids,
        CancellationToken cancellationToken = default)
        => await GuidsInsideLostContainerAsync(itemGuids, cancellationToken);

    // The guids, among the given ones, that sit directly or nested inside a container whose own status is Lost. Walks
    // up from each item through its ancestors, so the item's own status is never considered, only its containers'.
    private async Task<HashSet<Guid>> GuidsInsideLostContainerAsync(
        IReadOnlyCollection<Guid> itemGuids,
        CancellationToken cancellationToken)
    {
        if (itemGuids.Count == 0)
        {
            return [];
        }

        var guids = itemGuids.ToArray();

        FormattableString query = $"""
        WITH RECURSIVE climb AS
        (
            SELECT item.guid AS item_guid, item.parent_item_container_guid AS ancestor_guid
            FROM items AS item
            WHERE item.guid = ANY({guids}::uuid[])

            UNION ALL

            SELECT child.item_guid, ancestor.parent_item_container_guid
            FROM climb AS child
            INNER JOIN items AS ancestor
                ON ancestor.guid = child.ancestor_guid
        )
        SELECT DISTINCT climb.item_guid AS value
        FROM climb
        INNER JOIN items AS ancestor
            ON ancestor.guid = climb.ancestor_guid
        WHERE ancestor.status = {(short)ItemStatus.Lost};
        """;

        var inside = await context.Database.SqlQuery<Guid>(query).ToListAsync(cancellationToken);

        return [.. inside];
    }

    // Every item that sits directly or nested inside any lost container. Walks down from the lost containers, which are
    // normally few, so it is cheaper than climbing from every item.
    private async Task<Guid[]> AllGuidsInsideAnyLostContainerAsync(CancellationToken cancellationToken)
    {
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
        SELECT guid AS value FROM lost_subtree;
        """;

        var guids = await context.Database.SqlQuery<Guid>(query).ToListAsync(cancellationToken);

        return [.. guids];
    }

    public async Task<ItemDto?> GetInfoByGuidAsync(
        Guid entityGuid,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default)
    {
        var queryFiltered = ApplyPartitionFilter(
            context.Items.AsNoTracking(),
            childOfAnyOfThesePartitions);

        var item = await queryFiltered
            .Where(item => item.Guid == entityGuid)
            .Select(ItemDtoMappings.Projection)
            .SingleOrDefaultAsync(cancellationToken);

        if (item is null)
        {
            return null;
        }

        var insideLost = await GuidsInsideLostContainerAsync([entityGuid], cancellationToken);

        return insideLost.Contains(entityGuid) ? item with { InsideLostContainer = true } : item;
    }

    private static readonly Sort DefaultSort = new("guid", SortDirection.Ascending);

    private static readonly IReadOnlyDictionary<string, Expression<Func<Item, object?>>> ItemSortFields =
        new Dictionary<string, Expression<Func<Item, object?>>>
        {
            ["guid"] = i => i.Guid,
            ["article"] = i => i.ArticleGuid,
            ["parentcontainer"] = i => i.ParentItemContainerGuid,
            ["isfixed"] = i => i.IsFixed,
            ["expiresat"] = i => i.ExpiresAt,
        };

    public async Task<PagedResult<ItemDto>> GetManyInfoOrderedByGuidAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Sort? sort = null,
        string? search = null,
        ItemStatus? status = null,
        DateTimeOffset? expiresBefore = null,
        CancellationToken cancellationToken = default)
    {
        var queryFiltered = ApplyPartitionFilter(
            context.Items.AsNoTracking(),
            childOfAnyOfThesePartitions);

        queryFiltered = ApplySearch(queryFiltered, search);

        // Lost items, and items inside a lost container, are hidden unless a status is asked for explicitly. An
        // explicit status turns off that hiding and matches the status as given.
        Guid[]? insideLostToHide = null;

        if (status is { } requestedStatus)
        {
            queryFiltered = queryFiltered.Where(i => i.Status == requestedStatus);
        }
        else
        {
            insideLostToHide = await AllGuidsInsideAnyLostContainerAsync(cancellationToken);

            queryFiltered = queryFiltered
                .Where(i => i.Status == ItemStatus.Active)
                .Where(i => !insideLostToHide.Contains(i.Guid));
        }

        // An item without an expiry never matches.
        if (expiresBefore is not null)
        {
            queryFiltered = queryFiltered.Where(i => i.ExpiresAt != null && i.ExpiresAt <= expiresBefore);
        }

        var totalCount = await queryFiltered.CountAsync(cancellationToken);

        var items = await queryFiltered
            .ApplySort(sort, ItemSortFields, DefaultSort, i => i.Guid)
            .WithPagination(pagination)
            .Select(ItemDtoMappings.Projection)
            .ToListAsync(cancellationToken);

        // The default listing already excluded items inside a lost container, so only an explicit status filter can
        // surface them; flag those on the returned page.
        if (status is not null)
        {
            var insideLost = await GuidsInsideLostContainerAsync([.. items.Select(i => i.Guid)], cancellationToken);

            if (insideLost.Count > 0)
            {
                items = [.. items.Select(i => insideLost.Contains(i.Guid) ? i with { InsideLostContainer = true } : i)];
            }
        }

        return new PagedResult<ItemDto>(
            items,
            totalCount,
            pagination.Page.Value,
            pagination.Limit.Value,
            sort ?? DefaultSort);
    }

    // Items have no text field of their own; a search matches the external id
    // of the item's article (case-insensitive substring).
    private static IQueryable<Item> ApplySearch(IQueryable<Item> query, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return query;
        }

        var pattern = $"%{SearchPattern.Escape(search.Trim())}%";

        return query.Where(i =>
            EF.Functions.ILike((string)i.Article.ExternalId!, pattern, SearchPattern.EscapeChar));
    }

    private static IQueryable<Item> ApplyPartitionFilter(
        IQueryable<Item> query,
        IReadOnlyCollection<Guid>? partitionGuids)
        => query.WherePartitionAccessible(
            partitionGuids,
            item => item.Partitions,
            partition => partition.PartitionGuid);

    public async Task<IReadOnlyCollection<ItemDto>> GetLocationInfoByGuidOrderedByDepthAsync(
        Guid itemGuid,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default)
    {
        FormattableString query = $"""
        WITH RECURSIVE item_location AS
        (
            SELECT
                item.guid,
                item.parent_item_container_guid,
                0 AS depth
            FROM items AS item
            WHERE item.guid = {itemGuid}

            UNION ALL

            SELECT
                parent.guid,
                parent.parent_item_container_guid,
                child.depth + 1
            FROM items AS parent
            INNER JOIN item_location AS child
                ON parent.guid = child.parent_item_container_guid
        )
        SELECT guid
        FROM item_location
        ORDER BY depth;
        """;

        var guids = await context.Database
        .SqlQuery<Guid>(query)
        .ToListAsync(cancellationToken);

        var items = await context.Items
        .Where(i => guids.Contains(i.Guid))
        .Select(ItemDtoMappings.Projection)
        .ToListAsync(cancellationToken);

        var insideLost = await GuidsInsideLostContainerAsync(guids, cancellationToken);

        if (insideLost.Count > 0)
        {
            items = [.. items.Select(i => insideLost.Contains(i.Guid) ? i with { InsideLostContainer = true } : i)];
        }

        // The IN-based projection does not preserve the depth order produced by
        // the recursive query, so reorder the results to match: item first,
        // outward to the root container last.
        var orderByGuid = guids
            .Select((guid, index) => (guid, index))
            .ToDictionary(x => x.guid, x => x.index);

        return [.. items.OrderBy(item => item.Guid is { } g ? orderByGuid[g] : int.MaxValue)];
    }

    public async Task<IReadOnlyCollection<ItemDto>> GetLocationInfoByGuidAtInstantOrderedByDepthAsync(
        Guid itemGuid,
        DateTimeOffset at,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default)
    {
        // Walk the containment chain as it existed at the given instant.
        //
        // For each item in the chain, the parent is taken from the row of
        // item_parent_container_history whose validity period contains the
        // instant (valid_period @> at). Starting from the queried item, the
        // recursion follows that historical parent outward until an item has no
        // historical parent (it was a root at that instant) or no history row
        // covering the instant (the chain ends).
        FormattableString query = $"""
        WITH RECURSIVE item_location AS
        (
            SELECT
                history.item_guid AS guid,
                history.parent_item_container_guid,
                0 AS depth
            FROM item_parent_container_history AS history
            WHERE history.item_guid = {itemGuid}
            AND history.valid_period @> {at}::timestamptz

            UNION ALL

            SELECT
                parent_history.item_guid AS guid,
                parent_history.parent_item_container_guid,
                child.depth + 1
            FROM item_parent_container_history AS parent_history
            INNER JOIN item_location AS child
                ON parent_history.item_guid = child.parent_item_container_guid
            WHERE parent_history.valid_period @> {at}::timestamptz
        )
        SELECT guid
        FROM item_location
        ORDER BY depth;
        """;

        var guids = await context.Database
        .SqlQuery<Guid>(query)
        .ToListAsync(cancellationToken);

        var items = await context.Items
        .Where(i => guids.Contains(i.Guid))
        .Select(ItemDtoMappings.Projection)
        .ToListAsync(cancellationToken);

        // Preserve the depth ordering produced by the recursive query, since the
        // subsequent projection does not guarantee it.
        var orderByGuid = guids
            .Select((guid, index) => (guid, index))
            .ToDictionary(x => x.guid, x => x.index);

        return [.. items.OrderBy(item => item.Guid is { } g ? orderByGuid[g] : int.MaxValue)];
    }

    public async Task<IReadOnlyCollection<ItemMovimentDto>?> GetItemMovimentsInfoByGuidOrderedByOccurredAtAsync(Guid itemGuid, IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null, CancellationToken cancellationToken = default)
    {
        var exists = await ApplyPartitionFilter(context.Items.AsNoTracking(), childOfAnyOfThesePartitions)
        .AnyAsync(i => i.Guid == itemGuid, cancellationToken);

        if (!exists)
        {
            return null;
        }

        // The history of the item: its creation inside a container counts as its first movement. Losing an item is a
        // movement out of its container, and finding it a movement in, or out to nowhere for a loose item.
        var itemEvents = await context.ItemEvents
        .AsNoTracking()
        .Where(e => e.ItemGuid == itemGuid
            && (e.ItemEventType == ItemEventType.Moved
                || e.ItemEventType == ItemEventType.Lost
                || e.ItemEventType == ItemEventType.Found
                || (e.ItemEventType == ItemEventType.Created && e.ToItemContainerGuid != null)))
        .OrderBy(e => e.OccurredAt)
        .ToListAsync(cancellationToken);

        return [.. itemEvents.Select(e => e.ToMovimentDto())];
    }

    public async Task<IReadOnlyCollection<ItemContainerInventoryDto>> GetInventoryInfoByGuidAsync(
        IReadOnlyCollection<Guid>? itemContainerGuids = null,
        IReadOnlyCollection<Guid>? articleGuids = null,
        CancellationToken cancellationToken = default)
    {
        // Scoped to given containers: those containers are the query scope, so their direct contents count even when a
        // container is itself lost. Only items with their own lost status are left out here.
        if (itemContainerGuids is { Count: > 0 })
        {
            var scoped = itemContainerGuids.ToArray();

            var query = context.Items
                .Where(x => x.Status == ItemStatus.Active
                    && x.ParentItemContainerGuid != null
                    && scoped.Contains(x.ParentItemContainerGuid.Value));

            if (articleGuids is { Count: > 0 })
            {
                var scopedArticles = articleGuids.ToArray();
                query = query.Where(i => scopedArticles.Contains(i.ArticleGuid));
            }

            // Group on the server and count per article. EF Core cannot translate the LINQ CountBy operator to SQL,
            // so use GroupBy + Count(), which maps to a GROUP BY ... COUNT(*) query.
            return await query
                .GroupBy(item => item.ArticleGuid)
                .Select(group => new ItemContainerInventoryDto(group.Key, group.Count()))
                .ToListAsync(cancellationToken);
        }

        // Whole system: items sitting anywhere inside a lost container count as lost and are excluded, as are items
        // with their own lost status.
        var articleFilter = articleGuids is { Count: > 0 } ? articleGuids.ToArray() : null;

        FormattableString wholeQuery = $"""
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
            item.article_guid AS article_guid,
            COUNT(*)::int AS total_count
        FROM items AS item
        WHERE item.status = {(short)ItemStatus.Active}
          AND item.guid NOT IN (SELECT guid FROM lost_subtree)
          AND ({articleFilter}::uuid[] IS NULL OR item.article_guid = ANY({articleFilter}::uuid[]))
        GROUP BY item.article_guid;
        """;

        var rows = await context.Database
            .SqlQuery<InventoryRow>(wholeQuery)
            .ToListAsync(cancellationToken);

        return [.. rows.Select(r => new ItemContainerInventoryDto(r.ArticleGuid, r.TotalCount))];
    }

    public async Task<IReadOnlyCollection<ItemContainerInventoryDto>> GetInventoryInfoByGuidAtInstantAsync(
        Guid itemContainerGuid,
        DateTimeOffset at,
        IReadOnlyCollection<Guid>? articleGuids = null,
        bool includeDescendents = true,
        CancellationToken cancellationToken = default)
    {
        // Reconstruct the inventory of a container as it was at a specific instant.
        //
        // Containment at the instant is taken from item_parent_container_history
        // (the history row whose validity period contains the instant). The
        // "container set" is the set of container items whose direct contents are
        // counted: when descendants are included it is the root container plus
        // every descendant container that was nested in it at the instant;
        // otherwise it is just the root container. Items whose historical parent
        // is in the container set are then grouped by article and counted.
        //
        // Only container-typed items are recursed into, mirroring the live
        // descendant walk; all contained items are counted regardless of type.
        var articleFilter = articleGuids is { Count: > 0 }
            ? articleGuids.ToArray()
            : null;

        FormattableString query = $"""
        WITH RECURSIVE container_set AS
        (
            SELECT {itemContainerGuid} AS guid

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
        ),
        contained AS
        (
            SELECT contained_item.guid, contained_item.article_guid
            FROM item_parent_container_history AS history
            INNER JOIN container_set AS cs
                ON cs.guid = history.parent_item_container_guid
            INNER JOIN items AS contained_item
                ON contained_item.guid = history.item_guid
            WHERE history.valid_period @> {at}::timestamptz
              AND history.status = {(short)ItemStatus.Active}
              AND ({articleFilter}::uuid[] IS NULL OR contained_item.article_guid = ANY({articleFilter}::uuid[]))
        )
        SELECT
            article_guid AS article_guid,
            COUNT(*)::int AS total_count
        FROM contained
        GROUP BY article_guid;
        """;

        var rows = await context.Database
            .SqlQuery<InventoryRow>(query)
            .ToListAsync(cancellationToken);

        return [.. rows.Select(r => new ItemContainerInventoryDto(r.ArticleGuid, r.TotalCount))];
    }

    private sealed record InventoryRow(Guid ArticleGuid, int TotalCount);

    public async Task<IReadOnlyCollection<ItemContainerInventoryDto>> GetEventInventoryInfoByGuidAsync(
        Guid itemContainerGuid,
        IReadOnlyCollection<Guid>? articleGuids = null,
        bool includeDescendents = true,
        DateTimeOffset? at = null,
        CancellationToken cancellationToken = default)
    {
        // Event-based inventory per article for a container.
        //
        // The container set is the container plus (when descendants are included)
        // every descendant container in the live item tree. Only container-typed
        // items are recursed into, mirroring the entity-based descendant walk.
        //
        // For each event-tracked article, the net quantity is the sum of
        // quantities whose destination container is in the set minus the sum of
        // quantities whose origin container is in the set. A single transfer
        // between two containers that are both in the set nets to zero, which is
        // correct for the aggregate container view. Only non-zero nets are
        // returned.
        //
        // Every event type counts: a creation has only a destination, a deletion only
        // an origin, and a movement both. The container set is built from live items,
        // so the stock inside a container that was deleted is not counted anywhere.
        var articleFilter = articleGuids is { Count: > 0 }
            ? articleGuids.ToArray()
            : null;

        // A null upper bound means "all events"; coalesce to the maximum instant
        // so the single SQL statement can treat both cases uniformly.
        var upperBound = at ?? DateTimeOffset.MaxValue;

        FormattableString query = $"""
        WITH RECURSIVE container_set AS
        (
            SELECT {itemContainerGuid} AS guid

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
        SELECT
            moviment.article_guid AS article_guid,
            COALESCE(SUM(
                CASE
                    WHEN moviment.to_item_container_guid IN (SELECT guid FROM container_set) THEN moviment.quantity
                    ELSE 0
                END
                -
                CASE
                    WHEN moviment.from_item_container_guid IN (SELECT guid FROM container_set) THEN moviment.quantity
                    ELSE 0
                END
            ), 0) AS total_count
        FROM article_item_events AS moviment
        INNER JOIN events AS event
            ON event.guid = moviment.guid
        WHERE moviment.item_guid IS NULL
          AND event.occurred_at <= {upperBound}
          AND (
                moviment.to_item_container_guid IN (SELECT guid FROM container_set)
             OR moviment.from_item_container_guid IN (SELECT guid FROM container_set)
          )
          AND ({articleFilter}::uuid[] IS NULL OR moviment.article_guid = ANY({articleFilter}::uuid[]))
        GROUP BY moviment.article_guid
        HAVING COALESCE(SUM(
            CASE
                WHEN moviment.to_item_container_guid IN (SELECT guid FROM container_set) THEN moviment.quantity
                ELSE 0
            END
            -
            CASE
                WHEN moviment.from_item_container_guid IN (SELECT guid FROM container_set) THEN moviment.quantity
                ELSE 0
            END
        ), 0) <> 0;
        """;

        var rows = await context.Database
            .SqlQuery<EventInventoryRow>(query)
            .ToListAsync(cancellationToken);

        return [.. rows.Select(r => new ItemContainerInventoryDto(r.ArticleGuid, r.TotalCount))];
    }

    private sealed record EventInventoryRow(Guid ArticleGuid, double TotalCount);

    public Task<bool> ExistByGuidAsync(Guid itemGuid, IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null, CancellationToken cancellationToken = default)
    {
        var queryFiltered = ApplyPartitionFilter(
            context.Items.AsNoTracking(),
            childOfAnyOfThesePartitions);

        var itemTask = queryFiltered
            .Where(item => item.Guid == itemGuid)
            .AnyAsync(cancellationToken);

        return itemTask;
    }
}
