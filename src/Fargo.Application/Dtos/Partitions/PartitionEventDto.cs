using Fargo.Core.Events;

namespace Fargo.Application.Dtos.Partitions;

/// <param name="ActorGuid">
/// The actor that caused the event. The event is not removed with the actor, so the guid may name an actor that no
/// longer exists. It is the system actor for events no authenticated actor caused.
/// </param>
/// <param name="ChangedFields">
/// For an edit, the names of the fields that changed, never their values. Empty for every other type.
/// </param>
public sealed record PartitionEventDto(
    Guid Guid,
    Guid PartitionGuid,
    Guid ActorGuid,
    PartitionEventType EventType,
    DateTimeOffset OccurredAt,
    IReadOnlyList<string> ChangedFields
);

public static class PartitionEventDtoMapping
{
    public static PartitionEventDto ToDto(this PartitionEvent partitionEvent)
        => new(
            partitionEvent.Guid,
            partitionEvent.PartitionGuid,
            partitionEvent.ActorGuid,
            partitionEvent.PartitionEventType,
            partitionEvent.OccurredAt,
            partitionEvent.ChangedFields);
}
