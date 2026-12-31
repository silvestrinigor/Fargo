using Fargo.Core.Entities.SupplyOrders;
using System.Linq.Expressions;
using UnitsNet;

namespace Fargo.Application.Dtos.SupplyOrders;

/// <param name="CreatedItemGuids">
/// The items created for an entity-tracked article, one per received unit; empty for an event-tracked article.
/// </param>
public sealed record SupplyOrderReceiptLineDto(
    Guid ArticleGuid,
    Scalar Quantity,
    IReadOnlyCollection<Guid> CreatedItemGuids
);

/// <summary>
/// One recorded receiving operation against a supply order: what was taken in, when, by whom and into which
/// container.
/// </summary>
/// <param name="CorrelationGuid">Shared with the stock and item events the same operation produced.</param>
public sealed record SupplyOrderReceiptDto(
    Guid Guid,
    Guid SupplyOrderGuid,
    Guid ReceivingContainerGuid,
    DateTimeOffset ReceivedAt,
    Guid ActorGuid,
    Guid CorrelationGuid,
    IReadOnlyCollection<SupplyOrderReceiptLineDto> Lines
);

public static class SupplyOrderReceiptDtoMappings
{
    public static readonly Expression<Func<SupplyOrderReceipt, SupplyOrderReceiptDto>> Projection = receipt =>
        new SupplyOrderReceiptDto(
            receipt.Guid,
            receipt.SupplyOrderGuid,
            receipt.ReceivingContainerGuid,
            receipt.ReceivedAt,
            receipt.ActorGuid,
            receipt.CorrelationGuid,
            receipt.Lines
                .Select(line => new SupplyOrderReceiptLineDto(
                    line.ArticleGuid,
                    line.Quantity,
                    line.CreatedItemGuids))
                .ToArray());
}
