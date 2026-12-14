using Fargo.Application.IntegrationEvents;
using Fargo.RealtimeHub.Contracts;

namespace Fargo.RealtimeHub.Notifications;

/// <summary>
/// Maps broker integration events to the hub's wire contract.
/// </summary>
public static class IntegrationEventNotifications
{
    /// <summary>
    /// Returns <see langword="null"/> when the entity type is not one the hub knows.
    /// </summary>
    /// <remarks>
    /// A <c>.created</c> event is <see cref="EntityChangedNotification.ChangeTypes.Created"/>, a <c>.deleted</c> one is
    /// <see cref="EntityChangedNotification.ChangeTypes.Deleted"/>, and every other change is
    /// <see cref="EntityChangedNotification.ChangeTypes.Edited"/>. A stock event is
    /// <see cref="EntityChangedNotification.ChangeTypes.StockChanged"/>: <c>item.stock-*</c> names the container, with the
    /// article in its data, and <c>article-item.*</c>, written for entity-tracked items, names the article. The event type
    /// and the actor are passed through, so a client can tell a move from a permission change without reading the entity.
    /// A container event is about an item. The notification holds all of the message's <c>Data</c>;
    /// <see cref="IntegrationEventHubNotifier"/> removes what each connection may not see.
    /// </remarks>
    public static EntityChangedNotification? ToNotification(IntegrationEventMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var entityType = message.EntityType switch
        {
            IntegrationEntityTypes.Article or IntegrationEntityTypes.ArticleItem => EntityChangedNotification.EntityTypes.Article,
            IntegrationEntityTypes.Item or IntegrationEntityTypes.Container => EntityChangedNotification.EntityTypes.Item,
            IntegrationEntityTypes.User => EntityChangedNotification.EntityTypes.User,
            IntegrationEntityTypes.UserGroup => EntityChangedNotification.EntityTypes.UserGroup,
            IntegrationEntityTypes.ServiceAccount => EntityChangedNotification.EntityTypes.ServiceAccount,
            IntegrationEntityTypes.Partition => EntityChangedNotification.EntityTypes.Partition,
            _ => null,
        };

        if (entityType is null)
        {
            return null;
        }

        var isStock = message.EntityType == IntegrationEntityTypes.ArticleItem
            || message.EventType.StartsWith(IntegrationEventTypes.ItemStockPrefix, StringComparison.Ordinal);

        var changeType =
            isStock ? EntityChangedNotification.ChangeTypes.StockChanged
            : message.EventType.EndsWith(IntegrationEventTypes.CreatedSuffix, StringComparison.Ordinal) ? EntityChangedNotification.ChangeTypes.Created
            : message.EventType.EndsWith(IntegrationEventTypes.DeletedSuffix, StringComparison.Ordinal) ? EntityChangedNotification.ChangeTypes.Deleted
            : EntityChangedNotification.ChangeTypes.Edited;

        return new EntityChangedNotification(
            entityType,
            message.EntityGuid,
            changeType,
            message.EventType,
            message.ActorGuid,
            message.EventId,
            message.OccurredAt,
            message.Data);
    }
}
