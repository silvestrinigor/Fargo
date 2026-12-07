namespace Fargo.Application.Inbox;

/// <summary>
/// The <c>messageType</c> values the inbox accepts.
/// </summary>
public static class InboxMessageTypes
{
    // Event-tracked stock: one message is one stock event.
    public const string ArticleItemEventCreated = "ItemEventCreated";

    public const string ArticleItemEventMoved = "ItemEventMoved";

    public const string ArticleItemEventDeleted = "ItemEventDeleted";

    public const string ArticleItemEventLost = "ItemEventLost";

    public const string ArticleItemEventFound = "ItemEventFound";

    // Entity-tracked items.
    public const string ItemLost = "ItemLost";

    public const string ItemFound = "ItemFound";
}
