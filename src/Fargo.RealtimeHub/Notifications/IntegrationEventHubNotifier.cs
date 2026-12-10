using Fargo.Application.IntegrationEvents;
using Fargo.RealtimeHub.Connections;
using Fargo.RealtimeHub.Contracts;
using Fargo.RealtimeHub.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace Fargo.RealtimeHub.Notifications;

/// <summary>
/// Pushes each integration event received from the broker to the hub connections
/// whose actor can access at least one of the entity's partitions.
/// </summary>
/// <remarks>
/// <para>
/// The partitions come from the event itself
/// (<see cref="IntegrationEventMessage.PartitionGuids"/>), so routing needs no
/// database read. An event with no partitions reaches nobody.
/// </para>
/// <para>
/// What a connection learns beyond that the entity changed depends on its actor's permissions, see
/// <see cref="NotificationDataPolicy"/>: the connections are split by whether they may read the name and the details,
/// and each group gets the <c>Data</c> it may see. A connection that may see neither gets the notification without
/// <c>Data</c>.
/// </para>
/// </remarks>
public sealed class IntegrationEventHubNotifier(
    IHubContext<FargoHub, IFargoRealtimeClient> hubContext,
    RealtimeConnectionRegistry registry,
    ILogger<IntegrationEventHubNotifier> logger
) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEventMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (IntegrationEventNotifications.ToNotification(message) is not { } notification)
        {
            logger.UnknownEventType(message.EventId, message.EventType);

            return;
        }

        var connections = registry.GetConnectionsThatCanSee(message.PartitionGuids);

        if (connections.Count == 0)
        {
            return;
        }

        var namePermission = NotificationDataPolicy.NamePermission(message.EntityType);
        var detailsPermission = NotificationDataPolicy.DetailsPermission(message.EntityType);

        // Each connection reads its snapshot once, so a refresh in between cannot split its answers.
        var groups = connections.GroupBy(connection =>
        {
            var permissions = connection.Access.Permissions;

            return (
                Name: namePermission is { } name && permissions.Contains(name),
                Details: detailsPermission is { } details && permissions.Contains(details));
        });

        foreach (var group in groups)
        {
            var ids = group.Select(connection => connection.ConnectionId).ToList();
            var data = NotificationDataPolicy.Filter(notification.Data, group.Key.Name, group.Key.Details);

            await hubContext.Clients.Clients(ids).EntityChanged(notification with { Data = data });
        }

        logger.NotificationSent(message.EventId, message.EventType, connections.Count);
    }
}
