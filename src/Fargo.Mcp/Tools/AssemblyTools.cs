using Fargo.Client;
using Fargo.Client.Models;
using Fargo.Mcp.Authentication;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace Fargo.Mcp.Tools;

[McpServerToolType]
public static class AssemblyTools
{
    [McpServerTool(Name = "fargo_articles_assemble")]
    [Description("Assemble units of a kit or pack from its components, taken from a source container, into a destination container. An event-tracked kit records consumed events for the components and a produced event for the kit, and is rejected when the source container holds too little of a component. An entity-tracked kit creates one kit item per unit and consumes the component items into it (given by componentItemGuids, or the active items that expire soonest); a consumed item lives inside its kit item, counts as no stock and cannot change until the kit is disassembled. Requires the AssembleArticle permission. Returns the GUID of the assembly.")]
    public static async Task<string> AssembleArticleAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the kit or pack article.")] Guid articleGuid,
        [Description("Units to build. A whole number for an entity-tracked kit.")] double quantity,
        [Description("The GUID of the container the components are taken from.")] Guid sourceContainerGuid,
        [Description("The GUID of the container the kit is placed in.")] Guid destinationContainerGuid,
        [Description("Entity-tracked kits only: the component items to consume, exactly the number each component needs for the quantity, all directly inside the source container. Omit to take the active items that expire soonest.")] Guid[]? componentItemGuids = null,
        [Description("Entity-tracked kits only: when the kit items were produced (ISO 8601 UTC). Their expiry is this instant plus the shelf life of the kit article.")] DateTimeOffset? producedAt = null,
        [Description("Entity-tracked kits only: the partitions of the new kit items.")] Guid[]? partitionsToAdd = null,
        [Description("Reject the assembly when the destination would exceed its maximum mass. Off by default.")] bool enforceMaxMass = false,
        [Description("Reject the assembly when the destination would exceed its maximum volume. Off by default.")] bool enforceMaxVolume = false,
        [Description("A GUID that makes the call safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.")] Guid? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new ArticleAssembleDto
        {
            Quantity = new Scalar { Double = quantity },
            SourceContainerGuid = sourceContainerGuid,
            DestinationContainerGuid = destinationContainerGuid,
            ComponentItemGuids = componentItemGuids is { Length: > 0 } ? [.. componentItemGuids.Select(g => (Guid?)g)] : null,
            ProducedAt = producedAt,
            PartitionsToAdd = partitionsToAdd is { Length: > 0 } ? [.. partitionsToAdd.Select(g => (Guid?)g)] : null,
            EnforceMaxMass = enforceMaxMass,
            EnforceMaxVolume = enforceMaxVolume
        };

        var guid = await client.V1.Articles[articleGuid].Assemble.PostAsync(body, IdempotencyKeys.Header(idempotencyKey ?? Guid.NewGuid()), cancellationToken);

        return $"Assembled {quantity} of article '{articleGuid}'. Assembly '{guid}'.";
    }

    [McpServerTool(Name = "fargo_articles_disassemble")]
    [Description("Take whole units of a kit or pack apart: the kit leaves the source container and its components enter the destination container. An event-tracked kit records a consumed event for the kit and produced events for the components, and is rejected when the source container holds too few kits. For an entity-tracked kit give kitItemGuids, or omit it to take the active kit items that expire soonest; a kit item assembled in Fargo gets its consumed component items back, any other kit item gets new component items, and the kit item is deleted. Rejected when a component article is inactive. Requires the AssembleArticle permission. Returns the GUID of the disassembly.")]
    public static async Task<string> DisassembleArticleAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the kit or pack article.")] Guid articleGuid,
        [Description("Units to take apart. A whole number for an entity-tracked kit.")] double quantity,
        [Description("The GUID of the container the kit is taken from.")] Guid sourceContainerGuid,
        [Description("The GUID of the container the components are restored in.")] Guid destinationContainerGuid,
        [Description("Entity-tracked kits only: the kit items to take apart, exactly the quantity, all directly inside the source container. Omit to take the active kit items that expire soonest.")] Guid[]? kitItemGuids = null,
        [Description("Reject the disassembly when the destination would exceed its maximum mass. Off by default.")] bool enforceMaxMass = false,
        [Description("Reject the disassembly when the destination would exceed its maximum volume. Off by default.")] bool enforceMaxVolume = false,
        [Description("A GUID that makes the call safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.")] Guid? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new ArticleDisassembleDto
        {
            Quantity = new Scalar { Double = quantity },
            SourceContainerGuid = sourceContainerGuid,
            DestinationContainerGuid = destinationContainerGuid,
            KitItemGuids = kitItemGuids is { Length: > 0 } ? [.. kitItemGuids.Select(g => (Guid?)g)] : null,
            EnforceMaxMass = enforceMaxMass,
            EnforceMaxVolume = enforceMaxVolume
        };

        var guid = await client.V1.Articles[articleGuid].Disassemble.PostAsync(body, IdempotencyKeys.Header(idempotencyKey ?? Guid.NewGuid()), cancellationToken);

        return $"Disassembled {quantity} of article '{articleGuid}'. Assembly '{guid}'.";
    }

    [McpServerTool(Name = "fargo_assemblies_list")]
    [Description("List assemblies and disassemblies of kits and packs, optionally filtered by article, direction and time period, oldest first by default. Each one groups the stock events of its operation, which carry its GUID. Requires the ReadArticleItemEvents permission; only assemblies of articles accessible to the caller are returned.")]
    public static async Task<ListResult<AssemblySummary>> ListAssembliesAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("Only return assemblies of this kit or pack article GUID.")] Guid? articleGuid = null,
        [Description("Only return this direction: 1 is assemble, 2 is disassemble.")] int? direction = null,
        [Description("Only return assemblies at or after this instant (ISO 8601 UTC).")] DateTimeOffset? periodStart = null,
        [Description("Only return assemblies at or before this instant (ISO 8601 UTC).")] DateTimeOffset? periodEnd = null,
        [Description("Page number to retrieve, starting at 1.")] int? page = null,
        [Description("Maximum number of assemblies to return per page.")] int? limit = null,
        [Description("Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, articleguid, direction. Default: occurredat.")] string? sort = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var result = await client.V1.Assemblies.GetAsync(request =>
        {
            if (!string.IsNullOrWhiteSpace(sort))
            {
                request.QueryParameters.Sort = sort;
            }

            if (articleGuid.HasValue)
            {
                request.QueryParameters.ArticleGuid = articleGuid.Value;
            }

            if (direction.HasValue)
            {
                request.QueryParameters.Direction = direction.Value;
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

        return ListResult<AssemblySummary>.From(
            result?.Items?.Select(a => a.ToSummary()).ToArray(),
            result?.TotalCount,
            result?.Page,
            result?.TotalPages,
            result?.HasNextPage,
            result?.Sort);
    }

    [McpServerTool(Name = "fargo_assemblies_get")]
    [Description("Get one assembly or disassembly by its GUID. Requires the ReadArticleItemEvents permission.")]
    public static async Task<AssemblySummary?> GetAssemblyAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the assembly.")] Guid assemblyGuid,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var assembly = await client.V1.Assemblies[assemblyGuid].GetAsync(cancellationToken: cancellationToken);

        return assembly?.ToSummary();
    }
}
