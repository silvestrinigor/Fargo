using UnitsNet;

namespace Fargo.Application.Dtos.SupplyOrders;

/// <param name="ArticleGuid">Must be a line on the order.</param>
public sealed record SupplyOrderReceiveLineDto(
    Guid ArticleGuid,
    Scalar Quantity
);

/// <summary>
/// Goods are placed into the order's receiving container.
/// </summary>
/// <param name="EnforceMaxMass">
/// Reject the receipt when the receiving container would exceed its maximum mass with every line received. Off by
/// default.
/// </param>
/// <param name="EnforceMaxVolume">
/// Reject the receipt when the receiving container would exceed its maximum volume with every line received. Off by
/// default.
/// </param>
public sealed record SupplyOrderReceiveDto(
    IReadOnlyCollection<SupplyOrderReceiveLineDto> Lines,
    bool EnforceMaxMass = false,
    bool EnforceMaxVolume = false
);
