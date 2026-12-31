using Fargo.Web.Common;

namespace Fargo.Web.SupplyOrders;

/// <summary>
/// The <c>SupplyOrderStatus</c> numbers of the API contract.
/// </summary>
public static class SupplyOrderStatuses
{
    public const int Draft = 1;

    public const int Placed = 2;

    public const int PartiallyReceived = 3;

    public const int Received = 4;

    public const int Closed = 5;

    public const int Cancelled = 6;

    public static readonly IReadOnlyList<int> All = [Draft, Placed, PartiallyReceived, Received, Closed, Cancelled];

    public static bool IsEditable(int status) => status == Draft;

    public static bool CanPlace(int status) => status == Draft;

    public static bool CanReceive(int status) => status is Placed or PartiallyReceived or Received;

    public static bool CanCancel(int status) => status is Draft or Placed or PartiallyReceived;

    public static bool CanClose(int status) => status is PartiallyReceived or Received;
}

/// <summary>One supply order as the list shows it.</summary>
/// <param name="Status">A <c>SupplyOrderStatus</c> number.</param>
public sealed record SupplyOrderListItem(
    Guid Guid,
    string Reference,
    string? Description,
    int Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? PlacedAt,
    Guid? ReceivingContainerGuid);

/// <summary>One page of supply orders.</summary>
public sealed record SupplyOrderPage(IReadOnlyList<SupplyOrderListItem> Items, int TotalCount, bool HasNextPage);

/// <summary>What a list of supply orders asks for.</summary>
/// <param name="Status">A <c>SupplyOrderStatus</c> number, or <see langword="null"/> for every status.</param>
/// <param name="Search">Matched against the reference and description, or a full identifier.</param>
public sealed record SupplyOrderQuery(int? Status = null, string? Search = null);

/// <summary>
/// One line of an order: the article and its ordered, received and outstanding quantities.
/// </summary>
public sealed record SupplyOrderLineView(
    Guid ArticleGuid,
    double Ordered,
    double Received,
    double Outstanding,
    bool FullyReceived,
    bool OverReceived);

/// <param name="Partitions">The partitions the order is in, with their names once resolved.</param>
public sealed record SupplyOrderDetails(
    Guid Guid,
    string Reference,
    string? Description,
    int Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? PlacedAt,
    Guid? ReceivingContainerGuid,
    IReadOnlyList<NamedReference> Partitions,
    IReadOnlyList<SupplyOrderLineView> Lines)
{
    public string ShortId => Identifiers.Short(Guid);

    public bool IsEditable => SupplyOrderStatuses.IsEditable(Status);

    public SupplyOrderListItem AsListItem()
        => new(Guid, Reference, Description, Status, CreatedAt, PlacedAt, ReceivingContainerGuid);
}

/// <summary>One recorded receiving operation against an order.</summary>
/// <param name="CorrelationGuid">Shared with the stock and item events the same operation produced.</param>
public sealed record SupplyOrderReceiptView(
    Guid Guid,
    DateTimeOffset ReceivedAt,
    Guid ActorGuid,
    Guid ReceivingContainerGuid,
    Guid CorrelationGuid,
    IReadOnlyList<SupplyOrderReceiptLineView> Lines);

/// <param name="CreatedItemGuids">The items an entity-tracked line created; empty for an event-tracked line.</param>
public sealed record SupplyOrderReceiptLineView(Guid ArticleGuid, double Quantity, IReadOnlyList<Guid> CreatedItemGuids);

/// <summary>The topics of the supply order details.</summary>
public static class SupplyOrderTabs
{
    public const string General = "general";

    public const string Lines = "lines";

    public const string Receipts = "receipts";

    public const string Partitions = "partitions";
}
