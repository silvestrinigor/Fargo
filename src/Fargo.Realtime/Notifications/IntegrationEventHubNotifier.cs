using Fargo.Application.IntegrationEvents;
using Fargo.Realtime.Connections;
using Fargo.Realtime.Contracts;
using Fargo.Realtime.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace Fargo.Realtime.Notifications;

/// <summary>
/// Pushes each integration event received from the broker to the hub connections
/// whose actor can access at least one of the entity's partitions.
/// </summary>
/// <remarks>
/// The partitions come from the event itself
/// (<see cref="IntegrationEventMessage.PartitionGuids"/>), so routing needs no
/// database read. An event with no partitions reaches nobody.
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

        var connectionIds = registry.GetConnectionIdsThatCanSee(message.PartitionGuids);

        if (connectionIds.Count == 0)
        {
            return;
        }

        await hubContext.Clients.Clients(connectionIds).EntityChanged(notification);

        logger.NotificationSent(message.EventId, message.EventType, connectionIds.Count);
    }
}
