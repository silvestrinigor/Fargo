using Fargo.Core.Entities.SupplyOrders;
using Fargo.Core.Informations;
using System.Linq.Expressions;

namespace Fargo.Application.Dtos.SupplyOrders;

/// <summary>
/// What a supply order list returns: the order's own columns, without its partitions and lines.
/// <see cref="SupplyOrderDto"/>, from the get-by-guid query, has the rest.
/// </summary>
public sealed record SupplyOrderSummaryDto(
    Guid Guid,
    Name Reference,
    Description Description,
    SupplyOrderStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? PlacedAt,
    Guid? ReceivingContainerGuid
);

public static class SupplyOrderSummaryDtoMappings
{
    /// <summary>
    /// Expression tree, so the query provider can translate it to SQL. It reads only the order's own columns.
    /// </summary>
    public static readonly Expression<Func<SupplyOrder, SupplyOrderSummaryDto>> Projection = order => new SupplyOrderSummaryDto(
        order.Guid,
        order.Name!.Value,
        order.Description,
        order.Status,
        order.CreatedAt,
        order.PlacedAt,
        order.ReceivingContainerGuid
    );
}
