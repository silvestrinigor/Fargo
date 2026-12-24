using Fargo.Web.Articles;
using Fargo.Web.Items;
using Fargo.Web.Partitions;
using Fargo.Web.Resources;
using Fargo.Web.ServiceAccounts;
using Fargo.Web.Users;
using Microsoft.Extensions.Localization;

namespace Fargo.Web.Events;

/// <summary>
/// Words an event kind and a kind's own event type for display, dispatching to each kind's existing label helper so
/// the event types keep one spelling across the app. The event type numbers mean different things per kind, so they
/// are always worded together with the kind.
/// </summary>
public sealed class EventTypeText(
    IStringLocalizer<EventsText> events,
    IStringLocalizer<ArticleText> article,
    IStringLocalizer<ItemText> item,
    IStringLocalizer<PartitionText> partition,
    IStringLocalizer<UserText> user,
    IStringLocalizer<ServiceAccountText> serviceAccount)
{
    public string KindLabel(EventKind kind) => events[$"Kind_{kind}"];

    public string TypeLabel(EventKind kind, int value) => kind switch
    {
        EventKind.Article => ArticleLabels.EventType(article, value),
        EventKind.Item => ItemLabels.EventType(item, value),
        EventKind.Stock => StockEventLabels.EventType(item, value),
        EventKind.Partition => PartitionLabels.EventType(partition, value),
        EventKind.User => UserLabels.UserEventType(user, value),
        EventKind.UserGroup => UserLabels.UserGroupEventType(user, value),
        EventKind.ServiceAccount => ServiceAccountLabels.EventType(serviceAccount, value),
        _ => string.Empty
    };

    /// <summary>The value-and-label pairs for the event types of one kind, for the event-type select.</summary>
    public IReadOnlyList<(int Value, string Label)> TypeOptions(EventKind kind)
        => [.. EventLabels.TypeValues(kind).Select(value => (value, TypeLabel(kind, value)))];
}
