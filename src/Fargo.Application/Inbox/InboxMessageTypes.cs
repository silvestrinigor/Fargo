namespace Fargo.Application.Inbox;

/// <summary>
/// The <c>messageType</c> values the inbox accepts.
/// </summary>
public static class InboxMessageTypes
{
    // Event-tracked stock: one message is one stock operation.
    public const string StockAdded = "StockAdded";

    public const string StockMoved = "StockMoved";

    public const string StockRemoved = "StockRemoved";

    public const string StockLost = "StockLost";

    public const string StockFound = "StockFound";

    // Entity-tracked items.
    public const string ItemLost = "ItemLost";

    public const string ItemFound = "ItemFound";
}
