using Fargo.Core.Entities.Articles;
using UnitsNet;

namespace Fargo.Core.Entities.SupplyOrders;

/// <summary>
/// One article received by a <see cref="SupplyOrderReceipt"/>: the quantity taken in and, for
/// entity-tracked stock, the items it created.
/// </summary>
/// <remarks>
/// <see cref="CreatedItemGuids"/> is empty for an event-tracked article, which records an aggregate
/// quantity and no individual items. For an entity-tracked article it holds one item per received
/// unit, so its length equals <see cref="Quantity"/>.
/// </remarks>
public sealed class SupplyOrderReceiptLine
{
    public Guid Guid { get; private init; } = Guid.NewGuid();

    public Guid ReceiptGuid { get; private init; }

    public SupplyOrderReceipt Receipt { get; private init; } = null!;

    public Guid ArticleGuid { get; private init; }

    public Article Article { get; private init; } = null!;

    /// <summary>
    /// The quantity received into the receipt's container. Always strictly positive.
    /// </summary>
    public Scalar Quantity { get; private init; }

    /// <summary>
    /// The items created for an entity-tracked article, one per received unit; empty for an event-tracked article.
    /// </summary>
    public Guid[] CreatedItemGuids { get; private init; } = [];

    // Required by EF Core.
    private SupplyOrderReceiptLine() { }

    internal SupplyOrderReceiptLine(
        SupplyOrderReceipt receipt, Guid articleGuid, Scalar quantity, IReadOnlyList<Guid> createdItemGuids)
    {
        ArgumentNullException.ThrowIfNull(receipt);

        Receipt = receipt;
        ReceiptGuid = receipt.Guid;

        ArticleGuid = articleGuid;
        Quantity = quantity;
        CreatedItemGuids = [.. createdItemGuids];
    }
}
