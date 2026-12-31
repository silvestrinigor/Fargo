using Fargo.Core.Entities.Items;

namespace Fargo.Core.Entities.SupplyOrders;

/// <summary>
/// A record of one receiving operation against a <see cref="SupplyOrder"/>: which goods were taken in,
/// in what quantity, when, by whom and into which container.
/// </summary>
/// <remarks>
/// Append-only history, never edited or removed on its own; it is the authoritative detail behind a
/// line's running <see cref="SupplyOrderLine.ReceivedQuantity"/>. Its <see cref="CorrelationGuid"/> is
/// shared with the stock and item events the same operation produced, so the physical movements can be
/// traced back to it.
/// </remarks>
public sealed class SupplyOrderReceipt
{
    public Guid Guid { get; private init; } = Guid.NewGuid();

    public Guid SupplyOrderGuid { get; private init; }

    public SupplyOrder SupplyOrder { get; private init; } = null!;

    /// <summary>
    /// The container the goods were received into, as it was on the order when the receipt was taken.
    /// </summary>
    public Guid ReceivingContainerGuid { get; private init; }

    public Item? ReceivingContainer { get; private init; }

    public DateTimeOffset ReceivedAt { get; private init; }

    public Guid ActorGuid { get; private init; }

    /// <summary>
    /// Groups this receipt with the stock and item events of the same receiving operation.
    /// </summary>
    public Guid CorrelationGuid { get; private init; }

    public IReadOnlyCollection<SupplyOrderReceiptLine> Lines => lines;

    private readonly List<SupplyOrderReceiptLine> lines = [];

    // Required by EF Core.
    private SupplyOrderReceipt() { }

    internal SupplyOrderReceipt(
        SupplyOrder supplyOrder,
        Guid receivingContainerGuid,
        DateTimeOffset receivedAt,
        Guid actorGuid,
        Guid correlationGuid)
    {
        ArgumentNullException.ThrowIfNull(supplyOrder);

        SupplyOrder = supplyOrder;
        SupplyOrderGuid = supplyOrder.Guid;

        ReceivingContainerGuid = receivingContainerGuid;
        ReceivedAt = receivedAt;
        ActorGuid = actorGuid;
        CorrelationGuid = correlationGuid;
    }

    internal SupplyOrderReceiptLine AddLine(Guid articleGuid, UnitsNet.Scalar quantity, IReadOnlyList<Guid> createdItemGuids)
    {
        var line = new SupplyOrderReceiptLine(this, articleGuid, quantity, createdItemGuids);

        lines.Add(line);

        return line;
    }
}
