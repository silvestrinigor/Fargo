using Fargo.Web.Common;

namespace Fargo.Web.Events;

/// <summary>
/// Maps an <see cref="EventKind"/> to the things the UI derives from it without the API: the matching API kind
/// number, the entity page route, the entity kind for references, and the event types a kind can have. The words
/// for a kind and for its event types are localized by <c>EventTypeText</c>.
/// </summary>
public static class EventLabels
{
    // The numbers of Fargo.Core.Events.EventType, which the contract exposes as plain integers.
    private const int ArticleKind = 1;
    private const int UserKind = 2;
    private const int UserGroupKind = 3;
    private const int ServiceAccountKind = 4;
    private const int PartitionKind = 5;
    private const int ContainerKind = 6;
    private const int StockKind = 7;

    public static int ToApiKind(EventKind kind) => kind switch
    {
        EventKind.Article => ArticleKind,
        EventKind.Item => ContainerKind,
        EventKind.Stock => StockKind,
        EventKind.Partition => PartitionKind,
        EventKind.User => UserKind,
        EventKind.UserGroup => UserGroupKind,
        EventKind.ServiceAccount => ServiceAccountKind,
        _ => 0
    };

    public static EventKind? FromApiKind(int? kind) => kind switch
    {
        ArticleKind => EventKind.Article,
        ContainerKind => EventKind.Item,
        StockKind => EventKind.Stock,
        PartitionKind => EventKind.Partition,
        UserKind => EventKind.User,
        UserGroupKind => EventKind.UserGroup,
        ServiceAccountKind => EventKind.ServiceAccount,
        _ => null
    };

    /// <summary>The page of the entity an event of this kind happened to, with its guid, or null when it has none.</summary>
    public static string? EntityHref(EventKind kind, Guid entityGuid) => kind switch
    {
        EventKind.Article => $"/articles/{entityGuid}",
        EventKind.Item or EventKind.Stock => $"/items/{entityGuid}",
        EventKind.Partition => $"/partitions/{entityGuid}",
        EventKind.User => $"/users/{entityGuid}",
        EventKind.UserGroup => $"/user-groups/{entityGuid}",
        EventKind.ServiceAccount => $"/service-accounts/{entityGuid}",
        _ => null
    };

    /// <summary>The reference kind used to word a restricted entity and pick its icon.</summary>
    public static EntityKind ReferenceKind(EventKind kind) => kind switch
    {
        EventKind.Article or EventKind.Stock => EntityKind.Article,
        EventKind.Item => EntityKind.Item,
        EventKind.Partition => EntityKind.Partition,
        EventKind.User => EntityKind.User,
        EventKind.UserGroup => EntityKind.UserGroup,
        EventKind.ServiceAccount => EntityKind.ServiceAccount,
        _ => EntityKind.Article
    };

    /// <summary>The event kinds an entity of a given reference kind can have events for.</summary>
    public static IReadOnlyList<EventKind> KindsFor(EntityKind entityKind) => entityKind switch
    {
        EntityKind.Article => [EventKind.Article, EventKind.Stock],
        EntityKind.Item => [EventKind.Item, EventKind.Stock],
        EntityKind.Partition => [EventKind.Partition],
        EntityKind.User => [EventKind.User],
        EntityKind.UserGroup => [EventKind.UserGroup],
        EntityKind.ServiceAccount => [EventKind.ServiceAccount],
        _ => []
    };

    /// <summary>The event type numbers a kind can have, matching each kind's label helper.</summary>
    public static IReadOnlyList<int> TypeValues(EventKind kind) => kind switch
    {
        EventKind.Article => [1, 2, 3, 4, 5],
        EventKind.Item => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11],
        EventKind.Stock => [1, 2, 3, 4, 5, 6, 7, 8, 9],
        EventKind.Partition => [1, 2, 3],
        EventKind.User => [1, 2, 3, 4, 5, 6, 7, 8, 9],
        EventKind.UserGroup => [1, 2, 3, 4, 5, 6, 7],
        EventKind.ServiceAccount => [1, 2, 3, 4, 5, 6, 7],
        _ => []
    };
}
