using Fargo.Client;
using Fargo.Client.Models;
using Fargo.Mcp.Authentication;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace Fargo.Mcp.Tools;

[McpServerToolType]
public static class AssemblyTools
{
    [McpServerTool(Name = "fargo_items_assemble")]
    [Description("Assemble one entity-tracked kit or pack item from its component items. Give componentItemGuids: exactly the set the kit definition requires, with, for each component article, as many items as the kit needs, no duplicates and nothing extra. Every component must be active and sit directly inside one and the same container; the new kit item is created in that container. Each component is consumed into the kit item, where it counts as no stock and cannot change until the kit is disassembled. An event-tracked kit is assembled with fargo_articles_assemble instead. Requires the AssembleArticle permission. Returns the GUID of the new kit item.")]
    public static async Task<string> AssembleItemAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the entity-tracked kit or pack article to build.")] Guid kitArticleGuid,
        [Description("The component items to consume, exactly the set the kit definition requires, all active and directly inside one container.")] Guid[] componentItemGuids,
        [Description("When the kit item was produced (ISO 8601 UTC). Its expiry is this instant plus the shelf life of the kit article.")] DateTimeOffset? producedAt = null,
        [Description("The partitions of the new kit item.")] Guid[]? partitionsToAdd = null,
        [Description("Reject the assembly when the container would exceed its maximum mass. Off by default.")] bool enforceMaxMass = false,
        [Description("Reject the assembly when the container would exceed its maximum volume. Off by default.")] bool enforceMaxVolume = false,
        [Description("A GUID that makes the call safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.")] Guid? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new ItemAssembleDto
        {
            KitArticleGuid = kitArticleGuid,
            ComponentItemGuids = componentItemGuids is { Length: > 0 } ? [.. componentItemGuids.Select(g => (Guid?)g)] : [],
            ProducedAt = producedAt,
            PartitionsToAdd = partitionsToAdd is { Length: > 0 } ? [.. partitionsToAdd.Select(g => (Guid?)g)] : null,
            EnforceMaxMass = enforceMaxMass,
            EnforceMaxVolume = enforceMaxVolume
        };

        var guid = await client.V1.Items.Assemble.PostAsync(body, IdempotencyKeys.Header(idempotencyKey ?? Guid.NewGuid()), cancellationToken);

        return $"Assembled kit '{kitArticleGuid}'. Kit item '{guid}'.";
    }

    [McpServerTool(Name = "fargo_items_disassemble")]
    [Description("Take one active entity-tracked kit or pack item apart, in the container it sits in. A kit item assembled in Fargo gets its consumed component items back, active again in that container; any other kit item gets new component items, so the component articles must be active. The kit item is then deleted. An event-tracked kit is disassembled with fargo_articles_disassemble instead. Requires the AssembleArticle permission. Returns the GUIDs of the restored or created component items.")]
    public static async Task<string> DisassembleItemAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the active, entity-tracked kit or pack item to take apart.")] Guid kitItemGuid,
        [Description("Reject the disassembly when the container would exceed its maximum mass. Off by default.")] bool enforceMaxMass = false,
        [Description("Reject the disassembly when the container would exceed its maximum volume. Off by default.")] bool enforceMaxVolume = false,
        [Description("A GUID that makes the call safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.")] Guid? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new ItemDisassembleDto
        {
            KitItemGuid = kitItemGuid,
            EnforceMaxMass = enforceMaxMass,
            EnforceMaxVolume = enforceMaxVolume
        };

        var components = await client.V1.Items.Disassemble.PostAsync(body, IdempotencyKeys.Header(idempotencyKey ?? Guid.NewGuid()), cancellationToken);

        var list = components is { Count: > 0 } ? string.Join(", ", components.Select(g => g?.ToString())) : "none";

        return $"Disassembled kit item '{kitItemGuid}'. Components: {list}.";
    }

    [McpServerTool(Name = "fargo_articles_assemble")]
    [Description("Assemble whole kits of an event-tracked kit or pack, in one container. The components are consumed and the kit is produced, all inside the container. It records a StockConsumed event for each component and a StockProduced event for the kit in the container, joined by one correlation, and is rejected when the container holds too little of a component. Event-based stock is not unit-tracked, so quantity can assemble many kits at once. An entity-tracked kit is assembled with fargo_items_assemble instead. Requires the AssembleArticle permission. Returns the correlation GUID; list the events with fargo_item_events_list and correlationGuid.")]
    public static async Task<string> AssembleArticleAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the event-tracked kit or pack article.")] Guid articleGuid,
        [Description("Number of kits to assemble.")] double quantity,
        [Description("The GUID of the container the operation occurs in.")] Guid itemContainerGuid,
        [Description("When the kits were assembled (ISO 8601 UTC). Defaults to now.")] DateTimeOffset? occurredAt = null,
        [Description("Reject the assembly when the container would exceed its maximum mass. Off by default.")] bool enforceMaxMass = false,
        [Description("Reject the assembly when the container would exceed its maximum volume. Off by default.")] bool enforceMaxVolume = false,
        [Description("A GUID that makes the call safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.")] Guid? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var correlation = await client.V1.ItemEvents.Assembled.PostAsync(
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

    [McpServerTool(Name = "fargo_articles_disassemble")]
    [Description("Disassemble whole kits of an event-tracked kit or pack, in one container. The kit is consumed and its components are produced, all inside the container. It records a StockConsumed event for the kit and a StockProduced event for each component in the container, joined by one correlation, and is rejected when the container holds too few kits or a component article is inactive. Event-based stock is not unit-tracked, so quantity can disassemble many kits at once. An entity-tracked kit is disassembled with fargo_items_disassemble instead. Requires the AssembleArticle permission. Returns the correlation GUID; list the events with fargo_item_events_list and correlationGuid.")]
    public static async Task<string> DisassembleArticleAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the event-tracked kit or pack article.")] Guid articleGuid,
        [Description("Number of kits to disassemble.")] double quantity,
        [Description("The GUID of the container the operation occurs in.")] Guid itemContainerGuid,
        [Description("When the kits were disassembled (ISO 8601 UTC). Defaults to now.")] DateTimeOffset? occurredAt = null,
        [Description("Reject the disassembly when the container would exceed its maximum mass. Off by default.")] bool enforceMaxMass = false,
        [Description("Reject the disassembly when the container would exceed its maximum volume. Off by default.")] bool enforceMaxVolume = false,
        [Description("A GUID that makes the call safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.")] Guid? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var correlation = await client.V1.ItemEvents.Disassembled.PostAsync(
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
}
