using System.Text;

namespace Fargo.Application.IntegrationEvents;

/// <summary>
/// The entity types an integration event can be about. Each is also the first part of the event type.
/// </summary>
public static class IntegrationEntityTypes
{
    public const string Article = "article";

    /// <summary>
    /// A stock event, or a change of the item itself such as its partitions. For an entity-tracked item the entity is
    /// the item; for the stock of an event-tracked article, which has no item, the message names the article as the
    /// entity.
    /// </summary>
    public const string Item = "item";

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
/// <c>partitions-changed</c>), except for item events, whose names are <c>created</c>, <c>moved</c> and
/// <c>deleted</c>. An entity that is deleted has no stored event, and gets <c>&lt;entity&gt;.deleted</c>.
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

    public static string For<TEnum>(string entityType, TEnum change)
        where TEnum : struct, Enum
        => $"{entityType}.{ToKebabCase(change.ToString())}";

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