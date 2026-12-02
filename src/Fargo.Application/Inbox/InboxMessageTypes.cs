namespace Fargo.Application.Inbox;

/// <summary>
/// The <c>messageType</c> values the inbox accepts.
/// </summary>
public static class InboxMessageTypes
{
    // Event-tracked stock: one message is one stock event.
    public const string ItemEventCreated = "ItemEventCreated";

    public const string ItemEventMoved = "ItemEventMoved";

    public const string ItemEventDeleted = "ItemEventDeleted";

    public const string ItemEventLost = "ItemEventLost";

    public const string ItemEventFound = "ItemEventFound";

    // Entity-tracked items.
    public const string ItemLost = "ItemLost";

    public const string ItemFound = "ItemFound";
}