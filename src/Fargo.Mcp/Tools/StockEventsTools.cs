using Fargo.Client;
using Fargo.Client.Models;
using Fargo.Mcp.Authentication;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace Fargo.Mcp.Tools;

[McpServerToolType]
public static class StockEventsTools
{
    private const string IdempotencyKeyDescription = "A GUID that makes the call safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.";

    [McpServerTool(Name = "fargo_stock_events_add")]
    [Description("Add stock of an event-tracked article to a container: a StockAdded event of the container. Event-based stock is not unit-tracked, so a single event can add many units. Events are append-only: they are never edited or deleted through the API. An event cannot be dated before the stock history horizon of the article (the cutoff of event retention). Only for event-tracked articles; an entity-tracked item is created with fargo_items_create. Requires the CreateItem permission. Returns the recorded event's GUID.")]
    public static async Task<string> AddStockAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the event-tracked article.")] Guid articleGuid,
        [Description("The strictly positive quantity added.")] double quantity,
        [Description("The GUID of the container the stock is added to.")] Guid itemContainerGuid,
        [Description("Optional instant (ISO 8601 UTC) at which the stock was added. Defaults to now.")] DateTimeOffset? occurredAt = null,
        [Description("Reject the addition when the container would exceed its maximum mass (quantity times the article's mass). Off by default.")] bool enforceMaxMass = false,
        [Description("Reject the addition when the container would exceed its maximum volume (quantity times the volume of the article, its three dimensions multiplied). Off by default.")] bool enforceMaxVolume = false,
        [Description(IdempotencyKeyDescription)] Guid? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var guid = await client.V1.StockEvents.Added.PostAsync(
            new StockIncreaseDto
            {
                ArticleGuid = articleGuid,
                ItemContainerGuid = itemContainerGuid,
                Quantity = new Scalar { Double = quantity },
                OccurredAt = occurredAt,
                EnforceMaxMass = enforceMaxMass,
                EnforceMaxVolume = enforceMaxVolume,
            },
            IdempotencyKeys.Header(idempotencyKey ?? Guid.NewGuid()),
            cancellationToken);

        return $"Stock added event '{guid}' recorded in container '{itemContainerGuid}' for article '{articleGuid}'.";
    }

    [McpServerTool(Name = "fargo_stock_events_remove")]
    [Description("Remove stock of an event-tracked article from a container for good: a StockRemoved event of the container. Event-based stock is not unit-tracked, so you describe how much left and from where. Lost stock that may come back is recorded with fargo_stock_events_lost instead. Requires the CreateItem permission. Returns the recorded event's GUID.")]
    public static async Task<string> RemoveStockAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the event-tracked article.")] Guid articleGuid,
        [Description("The strictly positive quantity removed.")] double quantity,
        [Description("The GUID of the container the stock is removed from.")] Guid itemContainerGuid,
        [Description("Optional instant (ISO 8601 UTC) at which the stock was removed. Defaults to now.")] DateTimeOffset? occurredAt = null,
        [Description(IdempotencyKeyDescription)] Guid? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var guid = await client.V1.StockEvents.Removed.PostAsync(
            new StockDecreaseDto
            {
                ArticleGuid = articleGuid,
                ItemContainerGuid = itemContainerGuid,
                Quantity = new Scalar { Double = quantity },
                OccurredAt = occurredAt,
            },
            IdempotencyKeys.Header(idempotencyKey ?? Guid.NewGuid()),
            cancellationToken);

        return $"Stock removed event '{guid}' recorded in container '{itemContainerGuid}' for article '{articleGuid}'.";
    }

    [McpServerTool(Name = "fargo_stock_events_move")]
    [Description("Move stock of an event-tracked article from one container to another, which can be nested inside the first. It is two events saved together: a StockMovedTo event of the origin and a StockMovedFrom event of the destination, joined by one correlation. The caller needs access to both containers. To take stock out of a container for good, use fargo_stock_events_remove. An event cannot be dated before the stock history horizon of the article (the cutoff of event retention). Requires the CreateItem permission. Returns the correlation GUID; list both events with fargo_stock_events_list and correlationGuid.")]
    public static async Task<string> MoveStockAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the event-tracked article being moved.")] Guid articleGuid,
        [Description("The strictly positive quantity moved.")] double quantity,
        [Description("The GUID of the container the stock is moved from.")] Guid fromItemContainerGuid,
        [Description("The GUID of the container the stock is moved to.")] Guid toItemContainerGuid,
        [Description("Optional instant (ISO 8601 UTC) at which the stock was moved. Defaults to now.")] DateTimeOffset? occurredAt = null,
        [Description("Reject the move when the destination container would exceed its maximum mass (quantity times the article's mass). Off by default.")] bool enforceMaxMass = false,
        [Description("Reject the move when the destination container would exceed its maximum volume (quantity times the volume of the article, its three dimensions multiplied). Off by default.")] bool enforceMaxVolume = false,
        [Description(IdempotencyKeyDescription)] Guid? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var correlation = await client.V1.StockEvents.Moved.PostAsync(
            new StockMoveDto
            {
                ArticleGuid = articleGuid,
                FromItemContainerGuid = fromItemContainerGuid,
                ToItemContainerGuid = toItemContainerGuid,
                Quantity = new Scalar { Double = quantity },
                OccurredAt = occurredAt,
                EnforceMaxMass = enforceMaxMass,
                EnforceMaxVolume = enforceMaxVolume,
            },
            IdempotencyKeys.Header(idempotencyKey ?? Guid.NewGuid()),
            cancellationToken);

        return $"Moved {quantity} of article '{articleGuid}' from container '{fromItemContainerGuid}' to '{toItemContainerGuid}'. Correlation '{correlation}'.";
    }

    [McpServerTool(Name = "fargo_stock_events_lost")]
    [Description("Mark stock of an event-tracked article lost in a container: a StockLost event of the container. Like a removal it leaves the container's stock, and unlike a removal it can come back with fargo_stock_events_found. Only for event-tracked articles; an entity-tracked item is marked lost with fargo_items_mark_lost. Requires the MarkItemLost permission. Returns the recorded event's GUID.")]
    public static async Task<string> MarkStockLostAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the event-tracked article.")] Guid articleGuid,
        [Description("The strictly positive quantity lost.")] double quantity,
        [Description("The GUID of the container the stock was lost in.")] Guid itemContainerGuid,
        [Description("Optional instant (ISO 8601 UTC) at which the stock was lost. Defaults to now.")] DateTimeOffset? occurredAt = null,
        [Description(IdempotencyKeyDescription)] Guid? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var guid = await client.V1.StockEvents.Lost.PostAsync(
            new StockDecreaseDto
            {
                ArticleGuid = articleGuid,
                ItemContainerGuid = itemContainerGuid,
                Quantity = new Scalar { Double = quantity },
                OccurredAt = occurredAt,
            },
            IdempotencyKeys.Header(idempotencyKey ?? Guid.NewGuid()),
            cancellationToken);

        return $"Stock lost event '{guid}' recorded in container '{itemContainerGuid}' for article '{articleGuid}'.";
    }

    [McpServerTool(Name = "fargo_stock_events_found")]
    [Description("Mark lost stock of an event-tracked article found in a container: a StockFound event of the container. Only for event-tracked articles; an entity-tracked item is marked found with fargo_items_mark_found. Requires the MarkItemLost permission. Returns the recorded event's GUID.")]
    public static async Task<string> MarkStockFoundAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the event-tracked article.")] Guid articleGuid,
        [Description("The strictly positive quantity found.")] double quantity,
        [Description("The GUID of the container the stock was found in.")] Guid itemContainerGuid,
        [Description("Optional instant (ISO 8601 UTC) at which the stock was found. Defaults to now.")] DateTimeOffset? occurredAt = null,
        [Description("Reject the event when the container would exceed its maximum mass (quantity times the article's mass). Off by default.")] bool enforceMaxMass = false,
        [Description("Reject the event when the container would exceed its maximum volume (quantity times the volume of the article, its three dimensions multiplied). Off by default.")] bool enforceMaxVolume = false,
        [Description(IdempotencyKeyDescription)] Guid? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var guid = await client.V1.StockEvents.Found.PostAsync(
            new StockIncreaseDto
            {
                ArticleGuid = articleGuid,
                ItemContainerGuid = itemContainerGuid,
                Quantity = new Scalar { Double = quantity },
                OccurredAt = occurredAt,
                EnforceMaxMass = enforceMaxMass,
                EnforceMaxVolume = enforceMaxVolume,
            },
            IdempotencyKeys.Header(idempotencyKey ?? Guid.NewGuid()),
            cancellationToken);

        return $"Stock found event '{guid}' recorded in container '{itemContainerGuid}' for article '{articleGuid}'.";
    }

    [McpServerTool(Name = "fargo_stock_events_assemble")]
    [Description("Assemble whole kits of an event-tracked kit or pack, in one container. The components are consumed and the kit is produced, all inside the container. It records a StockConsumed event for each component and a StockProduced event for the kit in the container, joined by one correlation, and is rejected when the container holds too little of a component. Event-based stock is not unit-tracked, so quantity can assemble many kits at once. An entity-tracked kit is assembled with fargo_items_assemble instead. Requires the AssembleArticle permission. Returns the correlation GUID; list the events with fargo_stock_events_list and correlationGuid.")]
    public static async Task<string> AssembleArticleAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the event-tracked kit or pack article.")] Guid articleGuid,
        [Description("Number of kits to assemble.")] double quantity,
        [Description("The GUID of the container the operation occurs in.")] Guid itemContainerGuid,
        [Description("When the kits were assembled (ISO 8601 UTC). Defaults to now.")] DateTimeOffset? occurredAt = null,
        [Description("Reject the assembly when the container would exceed its maximum mass. Off by default.")] bool enforceMaxMass = false,
        [Description("Reject the assembly when the container would exceed its maximum volume. Off by default.")] bool enforceMaxVolume = false,
        [Description(IdempotencyKeyDescription)] Guid? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var correlation = await client.V1.StockEvents.Assembled.PostAsync(
            new StockAssemblyDto
            {
                ArticleGuid = articleGuid,
                ItemContainerGuid = itemContainerGuid,
                Quantity = new Scalar { Double = quantity },
                OccurredAt = occurredAt,
                EnforceMaxMass = enforceMaxMass,
                EnforceMaxVolume = enforceMaxVolume,
            },
            IdempotencyKeys.Header(idempotencyKey ?? Guid.NewGuid()),
            cancellationToken);

        return $"Assembled {quantity} of kit '{articleGuid}' in container '{itemContainerGuid}'. Correlation '{correlation}'.";
    }

    [McpServerTool(Name = "fargo_stock_events_disassemble")]
    [Description("Disassemble whole kits of an event-tracked kit or pack, in one container. The kit is consumed and its components are produced, all inside the container. It records a StockConsumed event for the kit and a StockProduced event for each component in the container, joined by one correlation, and is rejected when the container holds too few kits or a component article is inactive. Event-based stock is not unit-tracked, so quantity can disassemble many kits at once. An entity-tracked kit is disassembled with fargo_items_disassemble instead. Requires the AssembleArticle permission. Returns the correlation GUID; list the events with fargo_stock_events_list and correlationGuid.")]
    public static async Task<string> DisassembleArticleAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the event-tracked kit or pack article.")] Guid articleGuid,
        [Description("Number of kits to disassemble.")] double quantity,
        [Description("The GUID of the container the operation occurs in.")] Guid itemContainerGuid,
        [Description("When the kits were disassembled (ISO 8601 UTC). Defaults to now.")] DateTimeOffset? occurredAt = null,
        [Description("Reject the disassembly when the container would exceed its maximum mass. Off by default.")] bool enforceMaxMass = false,
        [Description("Reject the disassembly when the container would exceed its maximum volume. Off by default.")] bool enforceMaxVolume = false,
        [Description(IdempotencyKeyDescription)] Guid? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var correlation = await client.V1.StockEvents.Disassembled.PostAsync(
            new StockAssemblyDto
            {
                ArticleGuid = articleGuid,
                ItemContainerGuid = itemContainerGuid,
                Quantity = new Scalar { Double = quantity },
                OccurredAt = occurredAt,
                EnforceMaxMass = enforceMaxMass,
                EnforceMaxVolume = enforceMaxVolume,
            },
            IdempotencyKeys.Header(idempotencyKey ?? Guid.NewGuid()),
            cancellationToken);

        return $"Disassembled {quantity} of kit '{articleGuid}' in container '{itemContainerGuid}'. Correlation '{correlation}'.";
    }

    [McpServerTool(Name = "fargo_stock_events_list")]
    [Description("List stock events: the stock of containers, optionally filtered by container, article, correlation, event type, actor, and time period. A stock event belongs to a container: containerGuid is the container, and it carries articleGuid, quantity and stockEffect, the increase or decrease of the container's own stock, nested containers not included. It names no other container and no item. The types are StockAdded, StockRemoved, StockMovedTo, StockMovedFrom, StockLost, StockFound, StockConsumed, StockProduced and StockOpeningBalance. A move is a StockMovedTo of the origin and a StockMovedFrom of the destination; the two, the events of a kit assembly, and an entity item's item event with the stock events of its containers share a correlationGuid: filter by it to see the events of one operation the caller can access. Entity items count as a quantity of 1, and their stock events are history only. Events at the same instant list a stock decrease before an increase. Requires the ReadItemEvents permission; only stock events of containers accessible to the caller are returned.")]
    public static async Task<ListResult<StockEventSummary>> ListStockEventsAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("Only return stock events of this container GUID.")] Guid? containerGuid = null,
        [Description("Only return stock events of this article GUID.")] Guid? articleGuid = null,
        [Description("Only return the events of one operation: the halves of a stock move, or a kit assembly.")] Guid? correlationGuid = null,
        [Description("Only return events of this type id (see fargo_metadata_get, catalog 'stock-event-types').")] int? eventType = null,
        [Description("Only return events caused by this actor GUID.")] Guid? actorGuid = null,
        [Description("Only return events that occurred at or after this instant (ISO 8601 UTC).")] DateTimeOffset? periodStart = null,
        [Description("Only return events that occurred at or before this instant (ISO 8601 UTC).")] DateTimeOffset? periodEnd = null,
        [Description("Page number to retrieve, starting at 1.")] int? page = null,
        [Description("Maximum number of events to return per page.")] int? limit = null,
        [Description("Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, stockeventtype, containerguid. Default: occurredat.")] string? sort = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var result = await client.V1.StockEvents.GetAsync(request =>
        {
            if (containerGuid.HasValue)
            {
                request.QueryParameters.ContainerGuid = containerGuid.Value;
            }

            if (articleGuid.HasValue)
            {
                request.QueryParameters.ArticleGuid = articleGuid.Value;
            }

            if (correlationGuid.HasValue)
            {
                request.QueryParameters.CorrelationGuid = correlationGuid.Value;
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

        return ListResult<StockEventSummary>.From(
            result?.Items?.Select(e => e.ToSummary()).ToArray(),
            result?.TotalCount,
            result?.Page,
            result?.TotalPages,
            result?.HasNextPage,
            result?.Sort);
    }
}
