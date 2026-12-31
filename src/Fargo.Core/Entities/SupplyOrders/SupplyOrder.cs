using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Exceptions.SupplyOrders;
using Fargo.Core.Informations;
using UnitsNet;

namespace Fargo.Core.Entities.SupplyOrders;

/// <summary>
/// A document representing stock that is expected to be delivered.
/// </summary>
/// <remarks>
/// A supply order is pure intent: creating, placing or editing it changes no physical stock. Stock
/// is created only when goods are received against it; the receiving operation effects the stock
/// change (creating <c>Item</c>s or recording a stock event) and then calls
/// <see cref="RegisterReceipt"/> to advance this order's bookkeeping.
///
/// It always belongs to the global partition, which cannot be removed.
/// </remarks>
public sealed class SupplyOrder : Entity, IConcurrencyVersioned
{
    /// <summary>
    /// The human-facing reference, for example an order number or label. Stored as the entity name.
    /// </summary>
    public Name Reference
    {
        get => Name!.Value;
        private set => Name = value;
    }

    public SupplyOrderStatus Status { get; private set; } = SupplyOrderStatus.Draft;

    public DateTimeOffset CreatedAt { get; private init; }

    /// <summary>
    /// <see langword="null"/> while the order is still a draft.
    /// </summary>
    public DateTimeOffset? PlacedAt { get; private set; }

    /// <summary>
    /// The container item into which goods are received. A draft order may have none yet, but it cannot be placed
    /// without one: event-tracked stock always lives in a container.
    /// </summary>
    /// <remarks>
    /// The command handler validates that the item is a container accessible to the acting principal
    /// before it is assigned.
    /// </remarks>
    public Guid? ReceivingContainerGuid { get; private set; }

    public Item? ReceivingContainer { get; private set; }

    public IReadOnlyCollection<SupplyOrderLine> Lines => lines;

    private readonly List<SupplyOrderLine> lines = [];

    /// <summary>
    /// The receiving operations recorded against this order, each capturing what was taken in. Append-only.
    /// </summary>
    public IReadOnlyCollection<SupplyOrderReceipt> Receipts => receipts;

    private readonly List<SupplyOrderReceipt> receipts = [];

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    // Required by EF Core.
    private SupplyOrder()
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    {
        EntityType = EntityType.SupplyOrder;
    }

    private SupplyOrder(Name reference, DateTimeOffset createdAt)
        : this()
    {
        Reference = reference;
        CreatedAt = createdAt;

        AddPartition(FargoCoreWellKnowGuids.GlobalPartitionGuid);
    }

    public static SupplyOrder NewSupplyOrder(Name reference, DateTimeOffset createdAt) => new(reference, createdAt);

    /// <summary>
    /// Whether the lines and receiving container may be changed; only a draft order is editable.
    /// </summary>
    public bool IsEditable => Status == SupplyOrderStatus.Draft;

    /// <summary>
    /// Only valid while the order is a draft.
    /// </summary>
    /// <remarks>
    /// Both tracking modes may be ordered. An event-tracked article records an aggregate expected
    /// quantity; an entity-tracked article is ordered in whole units and received as individual items.
    /// </remarks>
    /// <exception cref="FargoCoreException">
    /// The order is not editable, the article is already on the order, or the quantity is not valid for
    /// the article's tracking mode.
    /// </exception>
    public SupplyOrderLine AddLine(Article article, Scalar orderedQuantity)
    {
        ThrowIfNotEditable();

        ArgumentNullException.ThrowIfNull(article);

        article.ThrowIfInactive("on a supply order");

        if (lines.Any(l => l.ArticleGuid == article.Guid))
        {
            throw new FargoCoreException(
                FargoErrorCodes.SupplyOrderArticleAlreadyOnOrder,
                $"Article '{article.Guid}' is already on this order.",
                FargoErrorType.InvalidOperation);
        }

        var line = new SupplyOrderLine(this, article, orderedQuantity);

        lines.Add(line);

        return line;
    }

    /// <summary>
    /// Only valid while the order is a draft.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The order is not editable, the article is not on the order, or the quantity is not strictly
    /// positive.
    /// </exception>
    public void ChangeLineQuantity(Guid articleGuid, Scalar orderedQuantity)
    {
        ThrowIfNotEditable();

        GetLineOrThrow(articleGuid).SetOrderedQuantity(orderedQuantity);
    }

    /// <summary>
    /// Only valid while the order is a draft.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The order is not editable or the article is not on the order.
    /// </exception>
    public void RemoveLine(Guid articleGuid)
    {
        ThrowIfNotEditable();

        lines.Remove(GetLineOrThrow(articleGuid));
    }

    /// <summary>
    /// Pass <see langword="null"/> to clear the container while the order is still a draft.
    /// </summary>
    /// <remarks>
    /// Allowed only while the order is a draft: once placed, the receiving location is fixed so goods
    /// arrive where the order committed to receive them. The caller must have validated that the
    /// container is accessible to the acting principal.
    /// </remarks>
    /// <exception cref="FargoCoreException">
    /// The order is not a draft, or the item is not a container-type article.
    /// </exception>
    public void SetReceivingContainer(Item? container)
    {
        ThrowIfNotEditable();

        if (container is not null && container.Article.ArticleType != ArticleType.Container)
        {
            throw new FargoCoreException(
                FargoErrorCodes.ItemNotAContainer,
                $"Item '{container.Guid}' is not a container item.",
                FargoErrorType.InvalidOperation);
        }

        ReceivingContainer = container;
        ReceivingContainerGuid = container?.Guid;
    }

    /// <summary>
    /// Commits the order, freezing its lines. Requires at least one line and a receiving container.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The order is not a draft, has no lines, or has no receiving container.
    /// </exception>
    public void Place(DateTimeOffset placedAt)
    {
        if (Status != SupplyOrderStatus.Draft)
        {
            throw new SupplyOrderNotDraftFargoCoreException(Status);
        }

        if (lines.Count == 0)
        {
            throw new FargoCoreException(
                FargoErrorCodes.SupplyOrderNoLines,
                "A supply order must have at least one line before it can be placed.",
                FargoErrorType.InvalidOperation);
        }

        if (ReceivingContainerGuid is null)
        {
            throw new FargoCoreException(
                FargoErrorCodes.SupplyOrderNoReceivingContainer,
                "A supply order must have a receiving container before it can be placed: event-tracked stock always lives in a container.",
                FargoErrorType.InvalidOperation);
        }

        Status = SupplyOrderStatus.Placed;
        PlacedAt = placedAt;
    }

    /// <summary>
    /// Records a receiving operation against the order: effects nothing physical itself, but captures what was
    /// received as a <see cref="SupplyOrderReceipt"/>, advances each line's received quantity and advances the
    /// order's status. Over-receipt is permitted, and a received order still accepts further receipts (it stays
    /// <see cref="SupplyOrderStatus.Received"/>).
    /// </summary>
    /// <remarks>
    /// This updates only the order's bookkeeping. The caller must have already effected the physical stock change
    /// (created items or appended events) under <paramref name="correlationGuid"/> before invoking this method, so
    /// the receipt and those events share one correlation.
    /// </remarks>
    /// <exception cref="FargoCoreException">
    /// The order is draft, closed or cancelled, there are no lines, an article is not on the order, or a quantity is
    /// not strictly positive.
    /// </exception>
    public SupplyOrderReceipt RegisterReceipt(
        Guid receivingContainerGuid,
        DateTimeOffset receivedAt,
        Guid actorGuid,
        Guid correlationGuid,
        IReadOnlyCollection<SupplyOrderReceiptLineInput> receiptLines)
    {
        if (Status is not (SupplyOrderStatus.Placed
            or SupplyOrderStatus.PartiallyReceived
            or SupplyOrderStatus.Received))
        {
            throw new SupplyOrderNotReceivableFargoCoreException(Status);
        }

        if (receiptLines is not { Count: > 0 })
        {
            throw new FargoCoreException(
                FargoErrorCodes.SupplyOrderReceiveNoLines,
                "A receive operation must include at least one line.",
                FargoErrorType.InvalidOperation);
        }

        var receipt = new SupplyOrderReceipt(this, receivingContainerGuid, receivedAt, actorGuid, correlationGuid);

        foreach (var receiptLine in receiptLines)
        {
            GetLineOrThrow(receiptLine.ArticleGuid).AddReceived(receiptLine.Quantity);

            receipt.AddLine(receiptLine.ArticleGuid, receiptLine.Quantity, receiptLine.CreatedItemGuids);
        }

        receipts.Add(receipt);

        // An order is Received once every line is fully (or over-) received.
        // IsFullyReceived never regresses once true (received only increases), so
        // receiving against an already-Received order leaves it Received.
        Status = lines.All(l => l.IsFullyReceived)
            ? SupplyOrderStatus.Received
            : SupplyOrderStatus.PartiallyReceived;

        return receipt;
    }

    /// <summary>
    /// Cancels the order. Not allowed once the order is received, closed, or
    /// already cancelled.
    /// </summary>
    /// <exception cref="FargoCoreException">The order is not in a cancellable state.</exception>
    public void Cancel()
    {
        if (Status is SupplyOrderStatus.Received
            or SupplyOrderStatus.Closed
            or SupplyOrderStatus.Cancelled)
        {
            throw new SupplyOrderNotCancellableFargoCoreException(Status);
        }

        Status = SupplyOrderStatus.Cancelled;
    }

    /// <summary>
    /// Finalizes the order. Allowed once at least some goods have been received.
    /// </summary>
    /// <exception cref="FargoCoreException">The order is not in a closable state.</exception>
    public void Close()
    {
        if (Status is not (SupplyOrderStatus.Received or SupplyOrderStatus.PartiallyReceived))
        {
            throw new SupplyOrderNotClosableFargoCoreException(Status);
        }

        Status = SupplyOrderStatus.Closed;
    }

    /// <summary>
    /// A supply order must keep the global partition.
    /// </summary>
    /// <exception cref="FargoCoreException">The partition is the global partition.</exception>
    protected override void ValidateRemovePartition(Guid partitionGuid)
    {
        if (partitionGuid == FargoCoreWellKnowGuids.GlobalPartitionGuid)
        {
            throw new FargoCoreException(
                FargoErrorCodes.SupplyOrderGlobalPartitionRequired,
                $"The global partition '{FargoCoreWellKnowGuids.GlobalPartitionGuid}' is mandatory and cannot be removed from a supply order.",
                FargoErrorType.InvalidOperation);
        }
    }

    private SupplyOrderLine GetLineOrThrow(Guid articleGuid)
        => lines.SingleOrDefault(l => l.ArticleGuid == articleGuid)
            ?? throw new FargoCoreException(
                FargoErrorCodes.SupplyOrderArticleNotOnOrder,
                $"Article '{articleGuid}' is not on this order.",
                FargoErrorType.InvalidOperation);

    private void ThrowIfNotEditable()
    {
        if (!IsEditable)
        {
            throw new SupplyOrderNotEditableFargoCoreException(Status);
        }
    }
}
