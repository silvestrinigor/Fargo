using Fargo.Client;
using Fargo.Client.Models;
using Fargo.Mcp.Authentication;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace Fargo.Mcp.Tools;

[McpServerToolType]
public static class ItemTools
{
    [McpServerTool(Name = "fargo_items_list")]
    [Description("List items, optionally paginated and filtered to those under specific partitions.")]
    public static async Task<ListResult<ItemSummary>> ListItemsAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("Page number to retrieve, starting at 1.")] int? page = null,
        [Description("Maximum number of items to return per page.")] int? limit = null,
        [Description("Only return items that belong to any of these partition GUIDs.")] Guid[]? partitions = null,
        [Description("Case-insensitive text to match against the article external id of the item.")] string? search = null,
        [Description("Sort field, optionally prefixed with '-' for descending (e.g. -guid). Fields: guid, article, parentcontainer, isfixed, expiresat.")] string? sort = null,
        [Description("Only return items with this status id: 1 active, 2 lost. A lost item keeps its container but does not count as stock. Lost items are hidden unless you pass status 2.")] int? status = null,
        [Description("Only return items that expire at or before this instant (ISO 8601 UTC): use the current time for the items that already expired, or a later one for those that expire soon. An item without a production date, or whose article has no shelf life, never expires. Sort by expiresat to see the first to expire.")] DateTimeOffset? expiresBefore = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var result = await client.V1.Items.GetAsync(request =>
        {
            if (page.HasValue)
            {
                request.QueryParameters.Page = page.Value;
            }

            if (limit.HasValue)
            {
                request.QueryParameters.Limit = limit.Value;
            }

            if (partitions is { Length: > 0 })
            {
                request.QueryParameters.ChildOfAnyOfThesePartitions =
                    [.. partitions.Select(g => (Guid?)g)];
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                request.QueryParameters.Search = search;
            }

            if (!string.IsNullOrWhiteSpace(sort))
            {
                request.QueryParameters.Sort = sort;
            }

            if (status.HasValue)
            {
                request.QueryParameters.Status = status.Value;
            }

            if (expiresBefore.HasValue)
            {
                request.QueryParameters.ExpiresBefore = expiresBefore.Value;
            }
        }, cancellationToken);

        return ListResult<ItemSummary>.From(
            result?.Items?.Select(i => i.ToSummary()).ToArray(),
            result?.TotalCount,
            result?.Page,
            result?.TotalPages,
            result?.HasNextPage,
            result?.Sort);
    }

    [McpServerTool(Name = "fargo_items_get")]
    [Description("Get a single item by its GUID.")]
    public static async Task<ItemSummary?> GetItemAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the item.")] Guid itemGuid,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var item = await client.V1.Items[itemGuid].GetAsync(cancellationToken: cancellationToken);

        return item?.ToSummary();
    }

    [McpServerTool(Name = "fargo_items_create")]
    [Description("Create a new item for an article, optionally placed in a parent container and partitions. Returns the GUID of the created item.")]
    public static async Task<Guid?> CreateItemAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the article this item is an instance of.")] Guid articleGuid,
        [Description("The GUID of the parent item container this item is placed in, if any.")] Guid? parentItemContainerGuid = null,
        [Description("The GUIDs of the partitions to add the item to.")] Guid[]? partitionsToAdd = null,
        [Description("Reject the call when the destination container would exceed its maximum mass. Off by default: without it the container can end up over its maximum.")] bool enforceMaxMass = false,
        [Description("When the unit was produced (ISO 8601 UTC), if known. It is not the time the item is created here: the shelf life of the article counts from it, and an item without it does not expire. It cannot be given afterwards and cannot be in the future. Cannot be combined with producedNow.")] DateTimeOffset? producedAt = null,
        [Description("Say the unit was produced when the item is created: the production date is the instant of the creation. Off by default. Use it instead of producedAt, not with it.")] bool producedNow = false,
        [Description("Reject the call when the destination container would exceed its maximum volume, the volumes of what is directly inside it. Off by default.")] bool enforceMaxVolume = false,
        [Description("A GUID that makes the call safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.")] Guid? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new ItemCreateDto
        {
            ArticleGuid = articleGuid,
            ParentItemContainerGuid = parentItemContainerGuid,
            PartitionsToAdd = partitionsToAdd?.Select(g => (Guid?)g).ToList(),
            EnforceMaxMass = enforceMaxMass,
            EnforceMaxVolume = enforceMaxVolume,
            ProducedAt = producedAt,
            ProducedNow = producedNow
        };

        return await client.V1.Items.PostAsync(body, IdempotencyKeys.Header(idempotencyKey ?? Guid.NewGuid()), cancellationToken);
    }

    [McpServerTool(Name = "fargo_items_delete")]
    [Description("Delete an item by its GUID.")]
    public static async Task<string> DeleteItemAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the item to delete.")] Guid itemGuid,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        await client.V1.Items[itemGuid].DeleteAsync(cancellationToken: cancellationToken);

        return $"Item '{itemGuid}' deleted.";
    }

    [McpServerTool(Name = "fargo_items_set_partitions")]
    [Description("Change the partitions an item belongs to in one request. At least one partition is required and none may be in both lists. The caller needs access to every partition it touches. Requires the ChangeItemPartitions permission, which is separate from the permission to update.")]
    public static async Task<string> SetItemPartitionsAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the item.")] Guid itemGuid,
        [Description("GUIDs of partitions to add.")] Guid[]? partitionsToAdd = null,
        [Description("GUIDs of partitions to remove.")] Guid[]? partitionsToRemove = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new PartitionMembershipsChangeDto
        {
            PartitionsToAdd = ToolInput.ToGuidList(partitionsToAdd),
            PartitionsToRemove = ToolInput.ToGuidList(partitionsToRemove)
        };

        await client.V1.Items[itemGuid].Partitions.PutAsync(body, cancellationToken: cancellationToken);

        return $"Item '{itemGuid}' partitions updated.";
    }

    [McpServerTool(Name = "fargo_items_move")]
    [Description("Place an item inside a container, recording a movement. Requires the MoveItem permission, which is separate from the permission to update. For event-tracked articles use the item event tools instead.")]
    public static async Task<string> MoveItemAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the item to move.")] Guid itemGuid,
        [Description("The GUID of the destination container item.")] Guid parentItemContainerGuid,
        [Description("Reject the move when the destination would exceed its maximum mass; a moved container weighs everything inside it. Off by default.")] bool enforceMaxMass = false,
        [Description("Reject the move when the destination would exceed its maximum volume, the volumes of what is directly inside it; a moved container takes its own volume only. Off by default.")] bool enforceMaxVolume = false,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        await client.V1.Items[itemGuid].Location.PutAsync(
            new ItemSetLocationDto { ParentItemContainerGuid = parentItemContainerGuid, EnforceMaxMass = enforceMaxMass, EnforceMaxVolume = enforceMaxVolume },
            cancellationToken: cancellationToken);

        return $"Item '{itemGuid}' moved into container '{parentItemContainerGuid}'.";
    }

    [McpServerTool(Name = "fargo_items_remove_from_container")]
    [Description("Remove an item from its current container, recording a movement with no destination. Requires the MoveItem permission. An item that is not in a container is left as it is.")]
    public static async Task<string> RemoveItemFromContainerAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the item to remove from its container.")] Guid itemGuid,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        await client.V1.Items[itemGuid].Location.DeleteAsync(cancellationToken: cancellationToken);

        return $"Item '{itemGuid}' removed from its container.";
    }

    [McpServerTool(Name = "fargo_items_mark_lost")]
    [Description("Mark an item lost. A lost item keeps its container and position but counts as no stock and takes no capacity, so it drops out of inventory, mass and volume. It can still be moved, and finding it leaves it where it is. A fixed item can be marked lost, and marking a lost item lost does nothing. Placing an item inside a lost container, or inside one nested in a lost container, makes it count as lost too. Requires the MarkItemLost permission. To record lost stock of an event-tracked article use fargo_item_events_lost.")]
    public static async Task<string> MarkItemLostAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the item that is lost.")] Guid itemGuid,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        await client.V1.Items[itemGuid].Lost.PutAsync(new ItemSetLostDto { IsLost = true }, cancellationToken: cancellationToken);

        return $"Item '{itemGuid}' marked lost.";
    }

    [McpServerTool(Name = "fargo_items_mark_found")]
    [Description("Mark a lost item found. It stays where it is; only its status changes back to active so it counts as stock again. Marking an item that is not lost found does nothing. Requires the MarkItemLost permission.")]
    public static async Task<string> MarkItemFoundAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the item that was found.")] Guid itemGuid,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        await client.V1.Items[itemGuid].Lost.PutAsync(
            new ItemSetLostDto { IsLost = false },
            cancellationToken: cancellationToken);

        return $"Item '{itemGuid}' marked found.";
    }

    [McpServerTool(Name = "fargo_items_fix")]
    [Description("Fix an item in place. A fixed item keeps its container and position but can no longer be moved into another container or removed from its container, so it stays put until it is unfixed. Fixing an item that is already fixed does nothing. A consumed kit component cannot be fixed until its kit is disassembled. Requires the FixItem permission.")]
    public static async Task<string> FixItemAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the item to fix in place.")] Guid itemGuid,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        await client.V1.Items[itemGuid].Fixed.PutAsync(new ItemSetFixedDto { IsFixed = true }, cancellationToken: cancellationToken);

        return $"Item '{itemGuid}' fixed in place.";
    }

    [McpServerTool(Name = "fargo_items_unfix")]
    [Description("Release a fixed item so it can be moved and removed again. It stays where it is; only its fixed state changes. Unfixing an item that is not fixed does nothing. Requires the FixItem permission.")]
    public static async Task<string> UnfixItemAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the item to release.")] Guid itemGuid,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        await client.V1.Items[itemGuid].Fixed.PutAsync(
            new ItemSetFixedDto { IsFixed = false },
            cancellationToken: cancellationToken);

        return $"Item '{itemGuid}' released.";
    }

    [McpServerTool(Name = "fargo_item_events_lost")]
    [Description("Record a lost event: a quantity of an event-tracked article that cannot be found, leaving the container it was in (required). Like a removal it leaves the stock of the container, and unlike a removal it can come back with fargo_item_events_found. Requires the MarkItemLost permission. Returns the recorded event's GUID.")]
    public static async Task<string> LostArticleItemEventAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the event-tracked article.")] Guid articleGuid,
        [Description("The strictly positive quantity lost.")] double quantity,
        [Description("The GUID of the container the quantity was lost from.")] Guid itemContainerGuid,
        [Description("Optional instant (ISO 8601 UTC) at which the stock was lost. Defaults to now.")] DateTimeOffset? occurredAt = null,
        [Description("A GUID that makes the call safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.")] Guid? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new ArticleItemEventCreateDto
        {
            ArticleGuid = articleGuid,
            EventType = await MetadataIds.ResolveAsync(client.V1.Metadata.ArticleItemEventTypes.GetAsync, "Lost", cancellationToken),
            Quantity = new Scalar { Double = quantity },
            ItemContainerGuid = itemContainerGuid,
            OccurredAt = occurredAt,
        };

        var guid = await client.V1.ArticleItemEvents.PostAsync(body, IdempotencyKeys.Header(idempotencyKey ?? Guid.NewGuid()), cancellationToken);

        return $"Lost event '{guid}' recorded for article '{articleGuid}'.";
    }

    [McpServerTool(Name = "fargo_item_events_found")]
    [Description("Record a found event: a quantity of lost stock of an event-tracked article that was found, entering a container (required). Requires the MarkItemLost permission. Returns the recorded event's GUID.")]
    public static async Task<string> FoundArticleItemEventAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the event-tracked article.")] Guid articleGuid,
        [Description("The strictly positive quantity found.")] double quantity,
        [Description("The GUID of the container the quantity was found in.")] Guid itemContainerGuid,
        [Description("Optional instant (ISO 8601 UTC) at which the stock was found. Defaults to now.")] DateTimeOffset? occurredAt = null,
        [Description("Reject the event when the container would exceed its maximum mass (quantity times the article's mass). Off by default.")] bool enforceMaxMass = false,
        [Description("Reject the event when the container would exceed its maximum volume (quantity times the volume of the article, its three dimensions multiplied). Off by default.")] bool enforceMaxVolume = false,
        [Description("A GUID that makes the call safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.")] Guid? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new ArticleItemEventCreateDto
        {
            ArticleGuid = articleGuid,
            EventType = await MetadataIds.ResolveAsync(client.V1.Metadata.ArticleItemEventTypes.GetAsync, "Found", cancellationToken),
            Quantity = new Scalar { Double = quantity },
            ItemContainerGuid = itemContainerGuid,
            OccurredAt = occurredAt,
            EnforceMaxMass = enforceMaxMass,
            EnforceMaxVolume = enforceMaxVolume,
        };

        var guid = await client.V1.ArticleItemEvents.PostAsync(body, IdempotencyKeys.Header(idempotencyKey ?? Guid.NewGuid()), cancellationToken);

        return $"Found event '{guid}' recorded for article '{articleGuid}'.";
    }

    [McpServerTool(Name = "fargo_items_get_location")]
    [Description("Get the location of an item: the chain of parent container items from the item up to its root container. When 'at' is supplied, the location is reconstructed from the item's containment history as it was at that instant.")]
    public static async Task<IReadOnlyList<ItemSummary>> GetItemLocationAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the item.")] Guid itemGuid,
        [Description("Optional instant (ISO 8601 UTC, e.g. 2026-03-01T12:00:00Z) at which to evaluate the location. When omitted, the current location is returned.")] DateTimeOffset? at = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var result = await client.V1.Items[itemGuid].Location.GetAsync(request =>
        {
            if (at.HasValue)
            {
                request.QueryParameters.At = at.Value;
            }
        }, cancellationToken);

        return result?.Select(i => i.ToSummary()).ToArray() ?? [];
    }

    [McpServerTool(Name = "fargo_items_list_moviments")]
    [Description("List the movement history of an item: each time it was moved between containers and when.")]
    public static async Task<IReadOnlyList<ItemMovimentSummary>> ListItemMovimentsAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the item.")] Guid itemGuid,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var result = await client.V1.Items[itemGuid].Moviments.GetAsync(cancellationToken: cancellationToken);

        return result?.Select(m => m.ToSummary()).ToArray() ?? [];
    }

    [McpServerTool(Name = "fargo_item_events_move")]
    [Description("Record a movement event: a quantity of an event-tracked article moved from one container to another. Event-tracked stock always lives in a container, so both containers are required; to take stock out of a container for good, record a removed event. Events are append-only: they are never edited or deleted through the API. An event cannot be dated before the stock history horizon of the article (the cutoff of event retention). Returns the recorded event's GUID.")]
    public static async Task<string> MoveItemAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the event-tracked article being moved.")] Guid articleGuid,
        [Description("The strictly positive quantity moved.")] double quantity,
        [Description("The GUID of the container the quantity leaves.")] Guid fromItemContainerGuid,
        [Description("The GUID of the container the quantity enters.")] Guid toItemContainerGuid,
        [Description("Optional instant (ISO 8601 UTC) at which the movement occurred. Defaults to now.")] DateTimeOffset? occurredAt = null,
        [Description("Reject the movement when the destination container would exceed its maximum mass (quantity times the article's mass). Off by default.")] bool enforceMaxMass = false,
        [Description("Reject the movement when the destination container would exceed its maximum volume (quantity times the volume of the article, its three dimensions multiplied). Off by default.")] bool enforceMaxVolume = false,
        [Description("A GUID that makes the call safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.")] Guid? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new ArticleItemEventCreateDto
        {
            ArticleGuid = articleGuid,
            EventType = await MetadataIds.ResolveAsync(client.V1.Metadata.ArticleItemEventTypes.GetAsync, "Moved", cancellationToken),
            Quantity = new Scalar { Double = quantity },
            FromItemContainerGuid = fromItemContainerGuid,
            ToItemContainerGuid = toItemContainerGuid,
            OccurredAt = occurredAt,
            EnforceMaxMass = enforceMaxMass,
            EnforceMaxVolume = enforceMaxVolume
        };

        var guid = await client.V1.ArticleItemEvents.PostAsync(body, IdempotencyKeys.Header(idempotencyKey ?? Guid.NewGuid()), cancellationToken);

        return $"Movement event '{guid}' recorded for article '{articleGuid}'.";
    }

    [McpServerTool(Name = "fargo_item_events_create")]
    [Description("Record an added event: a quantity of an event-tracked article that entered stock inside a container (required). Event-based stock is not unit-tracked, so a single event can create many units at once. Events are append-only: they are never edited or deleted through the API. An event cannot be dated before the stock history horizon of the article (the cutoff of event retention). Returns the recorded event's GUID.")]
    public static async Task<string> CreateArticleItemEventAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the event-tracked article.")] Guid articleGuid,
        [Description("The strictly positive quantity created.")] double quantity,
        [Description("The GUID of the container the quantity was created in.")] Guid itemContainerGuid,
        [Description("Optional instant (ISO 8601 UTC) at which the stock was added. Defaults to now.")] DateTimeOffset? occurredAt = null,
        [Description("Reject the addition when the container would exceed its maximum mass (quantity times the article's mass). Off by default.")] bool enforceMaxMass = false,
        [Description("Reject the addition when the container would exceed its maximum volume (quantity times the volume of the article, its three dimensions multiplied). Off by default.")] bool enforceMaxVolume = false,
        [Description("A GUID that makes the call safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.")] Guid? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new ArticleItemEventCreateDto
        {
            ArticleGuid = articleGuid,
            EventType = await MetadataIds.ResolveAsync(client.V1.Metadata.ArticleItemEventTypes.GetAsync, "Added", cancellationToken),
            Quantity = new Scalar { Double = quantity },
            ItemContainerGuid = itemContainerGuid,
            OccurredAt = occurredAt,
            EnforceMaxMass = enforceMaxMass,
            EnforceMaxVolume = enforceMaxVolume
        };

        var guid = await client.V1.ArticleItemEvents.PostAsync(body, IdempotencyKeys.Header(idempotencyKey ?? Guid.NewGuid()), cancellationToken);

        return $"Added event '{guid}' recorded for article '{articleGuid}'.";
    }

    [McpServerTool(Name = "fargo_item_events_delete")]
    [Description("Record a removed event: a quantity of an event-tracked article that left stock from a container (required), so the stock is out of the system. Event-based stock is not unit-tracked, so you describe how much left and from where rather than an item GUID. This records that stock left; it does not delete an event, because events are append-only. Returns the recorded event's GUID.")]
    public static async Task<string> DeleteArticleItemEventAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the event-tracked article.")] Guid articleGuid,
        [Description("The strictly positive quantity deleted.")] double quantity,
        [Description("The GUID of the container the quantity was deleted from.")] Guid itemContainerGuid,
        [Description("Optional instant (ISO 8601 UTC) at which the stock was removed. Defaults to now.")] DateTimeOffset? occurredAt = null,
        [Description("A GUID that makes the call safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.")] Guid? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new ArticleItemEventCreateDto
        {
            ArticleGuid = articleGuid,
            EventType = await MetadataIds.ResolveAsync(client.V1.Metadata.ArticleItemEventTypes.GetAsync, "Removed", cancellationToken),
            Quantity = new Scalar { Double = quantity },
            ItemContainerGuid = itemContainerGuid,
            OccurredAt = occurredAt
        };

        var guid = await client.V1.ArticleItemEvents.PostAsync(body, IdempotencyKeys.Header(idempotencyKey ?? Guid.NewGuid()), cancellationToken);

        return $"Removed event '{guid}' recorded for article '{articleGuid}'.";
    }

    [McpServerTool(Name = "fargo_item_events_list")]
    [Description("List item events (such as stock movements of event-tracked articles), optionally filtered by article, event type, actor, and time period. Each event carries the GUID of the actor that caused it (the system actor when no user or service account did). Item events belong to their article and are deleted with it. Requires the ReadArticleItemEvents permission; only events whose article is accessible to the caller are returned.")]
    public static async Task<ListResult<ArticleItemEventSummary>> ListArticleItemEventsAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("Only return events for this event-tracked article GUID.")] Guid? articleGuid = null,
        [Description("Only return events of this type id (see fargo_metadata_get, catalog 'article-item-event-types').")] int? eventType = null,
        [Description("Only return events caused by this actor GUID. Events keep the actor GUID after the actor is deleted.")] Guid? actorGuid = null,
        [Description("Only return events that occurred at or after this instant (ISO 8601 UTC).")] DateTimeOffset? periodStart = null,
        [Description("Only return events that occurred at or before this instant (ISO 8601 UTC).")] DateTimeOffset? periodEnd = null,
        [Description("Page number to retrieve, starting at 1.")] int? page = null,
        [Description("Maximum number of events to return per page.")] int? limit = null,
        [Description("Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, articleitemeventtype, articleguid. Default: occurredat.")] string? sort = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var result = await client.V1.ArticleItemEvents.GetAsync(request =>
        {
            if (!string.IsNullOrWhiteSpace(sort))
            {
                request.QueryParameters.Sort = sort;
            }

            if (articleGuid.HasValue)
            {
                request.QueryParameters.ArticleGuid = articleGuid.Value;
            }

            if (eventType.HasValue)
            {
                request.QueryParameters.EventType = eventType.Value;
            }

            if (actorGuid.HasValue)
            {
                request.QueryParameters.ActorGuid = actorGuid.Value;
            }

            if (periodStart.HasValue)
            {
                request.QueryParameters.PeriodStart = periodStart.Value;
            }

            if (periodEnd.HasValue)
            {
                request.QueryParameters.PeriodEnd = periodEnd.Value;
            }

            if (page.HasValue)
            {
                request.QueryParameters.Page = page.Value;
            }

            if (limit.HasValue)
            {
                request.QueryParameters.Limit = limit.Value;
            }
        }, cancellationToken);

        return ListResult<ArticleItemEventSummary>.From(
            result?.Items?.Select(e => e.ToSummary()).ToArray(),
            result?.TotalCount,
            result?.Page,
            result?.TotalPages,
            result?.HasNextPage,
            result?.Sort);
    }

    [McpServerTool(Name = "fargo_items_get_inventory")]
    [Description("Get the inventory of an item treated as a container: the count of contained items grouped by article. When 'at' is supplied, the inventory is reconstructed from the item containment history as it was at that instant.")]
    public static async Task<IReadOnlyList<ItemContainerInventorySummary>> GetItemInventoryAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the item (container).")] Guid itemGuid,
        [Description("Optional instant (ISO 8601 UTC, e.g. 2026-03-01T12:00:00Z) at which to evaluate the inventory. When omitted, the current inventory is returned.")] DateTimeOffset? at = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var result = await client.V1.Items[itemGuid].Inventory.GetAsync(request =>
        {
            if (at.HasValue)
            {
                request.QueryParameters.At = at.Value;
            }
        }, cancellationToken);

        return result?.Select(i => i.ToSummary()).ToArray() ?? [];
    }

    [McpServerTool(Name = "fargo_items_get_usage")]
    [Description("Get how much of its maximum mass and its maximum volume a container item uses. The mass counts everything inside the container, including the containers nested in it. The volume is the volume of what is directly inside it: the sum of the volumes (its three dimensions multiplied) of its items and event-tracked stock, with the same fields as the mass (used, maximum, utilization percentage) and containsItemsWithoutVolume for items with no volume, which count as zero. The maximum and the utilization percentage are null when the container has no maximum mass, and the percentage is above 100 when it holds more than the maximum. Items without a known mass count as zero and containsItemsWithoutMass says whether there are any. The figure is kept up to date in the background; calculatedAt is the age of the oldest stored figure behind it. Both carry a lost figure next to the used one: the mass or volume of lost items, lost event-tracked stock and, for the mass, everything inside a lost container below this one. Lost stock takes no capacity. Fails when the item is not a container.")]
    public static async Task<ItemContainerUsageSummary?> GetItemUsageAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the item (container).")] Guid itemGuid,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var result = await client.V1.Items[itemGuid].Usage.GetAsync(cancellationToken: cancellationToken);

        return result?.ToSummary();
    }

    [McpServerTool(Name = "fargo_item_events_list")]
    [Description("List item events: the history of what happened to entity-tracked items, optionally filtered by item, event type, actor, and time period. A created, moved, lost or found event records the item entering or leaving a container (fromItemContainerGuid and toItemContainerGuid, null when loose), and is recorded together with the matching article item event. An expired event is recorded when the shelf life of the item ends, with the system actor. A capacity changed event is recorded when the mass inside a container, nested containers included, moves it into another capacity band against its maximum mass (none below 50%, half 50%, high 80%, critical 90%, reached 100%, exceeded above 100%). A container without a maximum mass records none. A capacity event carries the previous and the new band, the used mass and the maximum mass, and is recorded by the maintenance service, so its actor is the system actor. A partitions changed event is recorded when the partitions of an item change, and its actor is the one that changed them. The events belong to their item and are deleted with it, so there is no deletion event: the removed article item event records it. Requires the ReadItemEvents permission; only events of items accessible to the caller are returned.")]
    public static async Task<ListResult<ItemEventSummary>> ListItemEventsAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("Only return events of this item GUID.")] Guid? itemGuid = null,
        [Description("Only return events of this type id (see fargo_metadata_get, catalog 'item-event-types').")] int? eventType = null,
        [Description("Only return events caused by this actor GUID.")] Guid? actorGuid = null,
        [Description("Only return events that occurred at or after this instant (ISO 8601 UTC).")] DateTimeOffset? periodStart = null,
        [Description("Only return events that occurred at or before this instant (ISO 8601 UTC).")] DateTimeOffset? periodEnd = null,
        [Description("Page number to retrieve, starting at 1.")] int? page = null,
        [Description("Maximum number of events to return per page.")] int? limit = null,
        [Description("Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, itemeventtype, itemguid. Default: occurredat.")] string? sort = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var result = await client.V1.ItemEvents.GetAsync(request =>
        {
            if (itemGuid.HasValue)
            {
                request.QueryParameters.ItemGuid = itemGuid.Value;
            }

            if (eventType.HasValue)
            {
                request.QueryParameters.EventType = eventType.Value;
            }

            if (actorGuid.HasValue)
            {
                request.QueryParameters.ActorGuid = actorGuid.Value;
            }

            if (periodStart.HasValue)
            {
                request.QueryParameters.PeriodStart = periodStart.Value;
            }

            if (periodEnd.HasValue)
            {
                request.QueryParameters.PeriodEnd = periodEnd.Value;
            }

            if (page.HasValue)
            {
                request.QueryParameters.Page = page.Value;
            }

            if (limit.HasValue)
            {
                request.QueryParameters.Limit = limit.Value;
            }

            if (!string.IsNullOrWhiteSpace(sort))
            {
                request.QueryParameters.Sort = sort;
            }
        }, cancellationToken);

        return ListResult<ItemEventSummary>.From(
            result?.Items?.Select(e => e.ToSummary()).ToArray(),
            result?.TotalCount,
            result?.Page,
            result?.TotalPages,
            result?.HasNextPage,
            result?.Sort);
    }
}
