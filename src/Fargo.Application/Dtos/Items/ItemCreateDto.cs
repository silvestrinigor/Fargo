namespace Fargo.Application.Dtos.Items;

/// <param name="EnforceMaxMass">
/// Reject the request when the destination container would exceed its maximum mass. Off by default: without it the
/// request succeeds even when the container ends up over its maximum.
/// </param>
public sealed record ItemCreateDto(
    Guid ArticleGuid,
    Guid? ParentItemContainerGuid = null,
    IReadOnlyCollection<Guid>? PartitionsToAdd = null,
    bool EnforceMaxMass = false
);
