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
    [Description("Assemble one entity-tracked kit or pack item. For a normal kit or pack give componentItemGuids: exactly the set the kit definition requires, with, for each component article, as many items as the kit needs, no duplicates and nothing extra. Every component must be active and sit directly inside one and the same container; the new kit item is created in that container. Each component is consumed into the kit item, where it counts as no stock and cannot change until the kit is disassembled. For a cross-mode pack (an entity-tracked pack of an event-tracked source) leave componentItemGuids empty and give containerGuid: the pack's worth of source stock is consumed from that container and one pack item is produced there; give restoreItemGuid to restore a consumed pack item of this article rather than create a new one. An event-tracked kit is assembled with fargo_stock_events_assemble instead. Requires the AssembleArticle permission. Returns the GUID of the new or restored kit item.")]
    public static async Task<string> AssembleItemAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the entity-tracked kit or pack article to build.")] Guid kitArticleGuid,
        [Description("The component items to consume, exactly the set the kit definition requires, all active and directly inside one container. Leave empty for a cross-mode pack.")] Guid[]? componentItemGuids = null,
        [Description("For a cross-mode pack, the container holding the event-tracked source stock, where the new pack item is placed.")] Guid? containerGuid = null,
        [Description("For a cross-mode pack, a consumed pack item of this article to restore instead of creating a new one.")] Guid? restoreItemGuid = null,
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
            ComponentItemGuids = componentItemGuids is { Length: > 0 } ? [.. componentItemGuids.Select(g => (Guid?)g)] : null,
            ContainerGuid = containerGuid,
            RestoreItemGuid = restoreItemGuid,
            ProducedAt = producedAt,
            PartitionsToAdd = partitionsToAdd is { Length: > 0 } ? [.. partitionsToAdd.Select(g => (Guid?)g)] : null,
            EnforceMaxMass = enforceMaxMass,
            EnforceMaxVolume = enforceMaxVolume
        };

        var guid = await client.V1.Items.Assemble.PostAsync(body, IdempotencyKeys.Header(idempotencyKey ?? Guid.NewGuid()), cancellationToken);

        return $"Assembled kit '{kitArticleGuid}'. Kit item '{guid}'.";
    }

    [McpServerTool(Name = "fargo_items_disassemble")]
    [Description("Take one active entity-tracked kit or pack item apart, in the container it sits in. For a normal kit or pack: a kit item assembled in Fargo gets its consumed component items back, active again in that container; any other kit item gets new component items, so the component articles must be active; the kit item is then deleted, and the restored or created component item GUIDs are returned. For a cross-mode pack (an entity-tracked pack of an event-tracked source) the pack's worth of source stock is produced in that container and the pack item becomes a consumed item a later assembly can restore; no component GUIDs are returned. An event-tracked kit is disassembled with fargo_stock_events_disassemble instead. Requires the AssembleArticle permission.")]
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
}
