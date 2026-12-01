using Fargo.Core.Informations;

namespace Fargo.Application.Dtos.SupplyOrders;

/// <param name="ReceivingContainerGuid">
/// A container accessible to the caller. It may be missing on a draft, but the order cannot be placed without one:
/// event-tracked stock always lives in a container.
/// </param>
public sealed record SupplyOrderCreateDto(
    Name Reference,
    Description? Description = null,
    Guid? ReceivingContainerGuid = null,
    IReadOnlyCollection<SupplyOrderLineCreateDto>? Lines = null,
    IReadOnlyCollection<Guid>? PartitionsToAdd = null
);
