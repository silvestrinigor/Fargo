using Fargo.Application.IntegrationEvents;
using Fargo.Realtime.Contracts;

namespace Fargo.Realtime.Notifications;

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
    /// <see cref="EntityChangedNotification.ChangeTypes.Edited"/>. An item event of an event-tracked article names the
    /// article, and is <see cref="EntityChangedNotification.ChangeTypes.StockChanged"/>.
    /// </remarks>
    public static EntityChangedNotification? ToNotification(IntegrationEventMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var entityType = message.EntityType switch
        {
            IntegrationEntityTypes.Article => EntityChangedNotification.EntityTypes.Article,
            IntegrationEntityTypes.Item => EntityChangedNotification.EntityTypes.Item,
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

        var isStock = IntegrationEventTypes.EntityOf(message.EventType) == IntegrationEntityTypes.Item
            && message.EntityType == IntegrationEntityTypes.Article;

        var changeType =
            isStock ? EntityChangedNotification.ChangeTypes.StockChanged
            : message.EventType.EndsWith(IntegrationEventTypes.CreatedSuffix, StringComparison.Ordinal) ? EntityChangedNotification.ChangeTypes.Created
            : message.EventType.EndsWith(IntegrationEventTypes.DeletedSuffix, StringComparison.Ordinal) ? EntityChangedNotification.ChangeTypes.Deleted
            : EntityChangedNotification.ChangeTypes.Edited;

        return new EntityChangedNotification(entityType, message.EntityGuid, changeType, message.EventId, message.OccurredAt);
    }
}