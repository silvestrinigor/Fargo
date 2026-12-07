using Fargo.Core.Entities.Partitions;

namespace Fargo.Core.Events;

/// <summary>
/// Something that happened to a partition. Append-only history owned by the partition: deleting it
/// deletes its events, so there is no deletion event.
/// </summary>
/// <remarks>
/// Seeing the events of a partition needs access to that partition.
/// </remarks>
public class PartitionEvent : Event
{
    public Guid PartitionGuid { get; private init; }

    public Partition Partition { get; private init; }

    public PartitionEventType PartitionEventType { get; private init; }

    /// <summary>
    /// For <see cref="PartitionEventType.Edited"/>, the names of the fields that changed (never their values).
    /// Empty for every other type.
    /// </summary>
    public string[] ChangedFields { get; private init; } = [];

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    // Required by EF Core.
    private PartitionEvent() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

    private PartitionEvent(
        Partition owner,
        PartitionEventType type,
        IReadOnlyList<string> changedFields,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(owner);

        EventType = EventType.Partition;

        PartitionGuid = owner.Guid;
        Partition = owner;

        PartitionEventType = type;
        ChangedFields = [.. changedFields];

        OccurredAt = occurredAt;
        ActorGuid = actorGuid;
    }

    public static PartitionEvent NewCreatedEvent(Partition owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, PartitionEventType.Created, [], occurredAt, actorGuid);

    public static PartitionEvent NewParentChangedEvent(Partition owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, PartitionEventType.ParentChanged, [], occurredAt, actorGuid);

    /// <exception cref="ArgumentException">No field is given.</exception>
    public static PartitionEvent NewEditedEvent(
        Partition owner,
        IReadOnlyList<string> changedFields,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(changedFields);

        if (changedFields.Count == 0)
        {
            throw new ArgumentException("An edit event must name at least one changed field.", nameof(changedFields));
        }

        return new(owner, PartitionEventType.Edited, changedFields, occurredAt, actorGuid);
    }
}
