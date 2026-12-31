using UnitsNet;

namespace Fargo.Core.Entities.SupplyOrders;

/// <summary>
/// One line of a receiving operation, passed to <see cref="SupplyOrder.RegisterReceipt"/> after the caller has
/// effected the physical stock change.
/// </summary>
/// <param name="CreatedItemGuids">
/// The items created for an entity-tracked article, one per received unit; empty for an event-tracked article.
/// </param>
public readonly record struct SupplyOrderReceiptLineInput(
    Guid ArticleGuid,
    Scalar Quantity,
    IReadOnlyList<Guid> CreatedItemGuids);
