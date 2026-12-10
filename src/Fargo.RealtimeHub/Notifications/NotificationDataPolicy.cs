using Fargo.Application.IntegrationEvents;
using Fargo.Core.Entities.Actors;
using System.Text.Json.Nodes;

namespace Fargo.RealtimeHub.Notifications;

/// <summary>
/// Which permission lets an actor see the <c>Data</c> of a notification, the rule the API applies to the same
/// information.
/// </summary>
/// <remarks>
/// Partition access, which decides who receives a notification at all, is not enough: the API also requires the
/// permission to read the entity, and another to read its events. The name of the entity is information about the
/// entity; every other key of <c>Data</c> is information about the event, so it follows the permission to read the
/// entity's events. An entity type that is not listed here has no permission, so nobody sees its data.
/// </remarks>
internal static class NotificationDataPolicy
{
    public const string NameKey = IntegrationEventMessage.NameKey;

    /// <summary>
    /// The permission to read the name of the entity of an event, by its integration entity type. An item and a
    /// container are named after their article.
    /// </summary>
    public static ActionType? NamePermission(string integrationEntityType) => integrationEntityType switch
    {
        IntegrationEntityTypes.Article or IntegrationEntityTypes.ArticleItem
            or IntegrationEntityTypes.Item or IntegrationEntityTypes.Container => ActionType.ReadArticle,
        IntegrationEntityTypes.User => ActionType.ReadUser,
        IntegrationEntityTypes.UserGroup => ActionType.ReadUserGroup,
        IntegrationEntityTypes.ServiceAccount => ActionType.ReadServiceAccount,
        IntegrationEntityTypes.Partition => ActionType.ReadPartition,
        _ => null,
    };

    /// <summary>
    /// The permission to read the details of an event, by its integration entity type.
    /// </summary>
    public static ActionType? DetailsPermission(string integrationEntityType) => integrationEntityType switch
    {
        IntegrationEntityTypes.Article => ActionType.ReadArticleEvents,
        IntegrationEntityTypes.ArticleItem => ActionType.ReadArticleItemEvents,
        IntegrationEntityTypes.Item or IntegrationEntityTypes.Container => ActionType.ReadItemEvents,
        IntegrationEntityTypes.User => ActionType.ReadUserEvents,
        IntegrationEntityTypes.UserGroup => ActionType.ReadUserGroupEvents,
        IntegrationEntityTypes.ServiceAccount => ActionType.ReadServiceAccountEvents,
        IntegrationEntityTypes.Partition => ActionType.ReadPartitionEvents,
        _ => null,
    };

    /// <summary>
    /// Returns a copy of <paramref name="data"/> with only the parts the caller may see, or <see langword="null"/>
    /// when nothing is left.
    /// </summary>
    public static JsonObject? Filter(JsonObject? data, bool includeName, bool includeDetails)
    {
        if (data is null || (!includeName && !includeDetails))
        {
            return null;
        }

        var filtered = new JsonObject();

        foreach (var (key, value) in data)
        {
            if (key == NameKey ? includeName : includeDetails)
            {
                filtered[key] = value?.DeepClone();
            }
        }

        return filtered.Count == 0 ? null : filtered;
    }
}
