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
public sealed record SupplyOrderReceiveDto(
    IReadOnlyCollection<SupplyOrderReceiveLineDto> Lines
);
