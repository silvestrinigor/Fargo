using Fargo.Core.Events;
using System.Text;

namespace Fargo.Application.IntegrationEvents;

/// <summary>
/// The entity types an integration event can be about. Each is also the first part of the event type.
/// </summary>
public static class IntegrationEntityTypes
{
    public const string Article = "article";

    /// <summary>
    /// An item, for the events of its own history: created, moved, lost, found, expired, partitions changed, and
    /// deleted.
    /// </summary>
    public const string Item = "item";

    /// <summary>
    /// The own stock of a container, for its stock events (<c>stock.added</c>, <c>stock.moved-to</c> and so on).
    /// </summary>
    public const string Stock = "stock";


    public const string User = "user";

    public const string UserGroup = "user-group";

    public const string ServiceAccount = "service-account";

    public const string Partition = "partition";

    /// <summary>
    /// A container item, for the events about its capacity. They carry the capacity band the container moved into.
    /// </summary>
    public const string Container = "container";
}

/// <summary>
/// The event types, which are also the RabbitMQ routing keys: <c>&lt;entity&gt;.&lt;change&gt;</c>, both in
/// kebab case, for example <c>article.partitions-changed</c> or <c>user-group.parent-changed</c>.
/// </summary>
/// <remarks>
/// The change is the name of the stored event type (<c>ArticleEventType.PartitionsChanged</c> becomes
/// <c>partitions-changed</c>). An entity that is deleted has no stored event, and gets <c>&lt;entity&gt;.deleted</c>;
/// for an item, the stock removal recorded with the deletion produces it.
/// </remarks>
public static class IntegrationEventTypes
{
    public const string ArticleCreated = "article.created";

    public const string ArticleEdited = "article.edited";

    public const string ArticleDeleted = "article.deleted";

    public const string ItemCreated = "item.created";

    public const string ItemMoved = "item.moved";

    public const string ItemDeleted = "item.deleted";

    public const string CreatedSuffix = ".created";

    public const string DeletedSuffix = ".deleted";

    /// <summary>
    /// Every event type Fargo can publish, sorted by routing key. A newly added stored-event enum member appears here
    /// automatically; deletion types are added explicitly because they have no stored event.
    /// </summary>
    public static IReadOnlyList<string> All { get; } = BuildAll();

    public static string For<TEnum>(string entityType, TEnum change)
        where TEnum : struct, Enum
        => $"{entityType}.{ToKebabCase(change.ToString())}";

    /// <summary>
    /// The routing key of a stock event: the <c>Stock</c> prefix of the type name is dropped, so
    /// <c>StockEventType.StockMovedTo</c> becomes <c>stock.moved-to</c>.
    /// </summary>
    public static string ForStock(Core.Events.StockEventType change)
    {
        var name = change.ToString();

        var trimmed = name.StartsWith("Stock", StringComparison.Ordinal) ? name["Stock".Length..] : name;

        return $"{IntegrationEntityTypes.Stock}.{ToKebabCase(trimmed)}";
    }

    public static string Deleted(string entityType) => entityType + DeletedSuffix;

    /// <summary>
    /// The entity part of an event type: <c>user-group</c> for <c>user-group.parent-changed</c>.
    /// </summary>
    public static string EntityOf(string eventType)
    {
        ArgumentNullException.ThrowIfNull(eventType);

        var dot = eventType.IndexOf('.', StringComparison.Ordinal);

        return dot < 0 ? eventType : eventType[..dot];
    }

    private static IReadOnlyList<string> BuildAll()
    {
        var types = new HashSet<string>(StringComparer.Ordinal)
        {
            Deleted(IntegrationEntityTypes.Article),
            Deleted(IntegrationEntityTypes.Item),
            Deleted(IntegrationEntityTypes.User),
            Deleted(IntegrationEntityTypes.UserGroup),
            Deleted(IntegrationEntityTypes.ServiceAccount),
            Deleted(IntegrationEntityTypes.Partition),
        };

        Add<ArticleEventType>(types, IntegrationEntityTypes.Article);
        Add<UserEventType>(types, IntegrationEntityTypes.User);
        Add<UserGroupEventType>(types, IntegrationEntityTypes.UserGroup);
        Add<ServiceAccountEventType>(types, IntegrationEntityTypes.ServiceAccount);
        Add<PartitionEventType>(types, IntegrationEntityTypes.Partition);

        foreach (var change in Enum.GetValues<ItemEventType>())
        {
            var entityType = change == ItemEventType.CapacityChanged
                ? IntegrationEntityTypes.Container
                : IntegrationEntityTypes.Item;
            types.Add(For(entityType, change));
        }

        foreach (var change in Enum.GetValues<StockEventType>().Where(x => x != StockEventType.StockOpeningBalance))
        {
            types.Add(ForStock(change));
        }

        return [.. types.Order(StringComparer.Ordinal)];
    }

    private static void Add<TEnum>(ISet<string> types, string entityType)
        where TEnum : struct, Enum
    {
        foreach (var change in Enum.GetValues<TEnum>())
        {
            types.Add(For(entityType, change));
        }
    }

    private static string ToKebabCase(string name)
    {
        var builder = new StringBuilder(name.Length + 4);

        for (var i = 0; i < name.Length; i++)
        {
            if (char.IsUpper(name[i]) && i > 0)
            {
                builder.Append('-');
            }

            builder.Append(char.ToLowerInvariant(name[i]));
        }

        return builder.ToString();
    }
}
