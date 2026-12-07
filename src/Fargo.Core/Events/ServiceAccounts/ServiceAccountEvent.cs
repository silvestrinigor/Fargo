using Fargo.Core.Entities.Actors;

namespace Fargo.Core.Events;

/// <summary>
/// Something that happened to a service account. Append-only history owned by the service account's actor: deleting it
/// deletes its events, so there is no deletion event.
/// </summary>
/// <remarks>
/// The event belongs to the service account's actor row. A secret rotation records no secret value.
/// </remarks>
public class ServiceAccountEvent : Event
{
    public Guid ServiceAccountGuid { get; private init; }

    public Actor TargetActor { get; private init; }

    public ServiceAccountEventType ServiceAccountEventType { get; private init; }

    /// <summary>
    /// For <see cref="ServiceAccountEventType.Edited"/>, the names of the fields that changed (never their values).
    /// Empty for every other type.
    /// </summary>
    public string[] ChangedFields { get; private init; } = [];

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    // Required by EF Core.
    private ServiceAccountEvent() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

    private ServiceAccountEvent(
        Actor owner,
        ServiceAccountEventType type,
        IReadOnlyList<string> changedFields,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(owner);

        EventType = EventType.ServiceAccount;

        ServiceAccountGuid = owner.Guid;
        TargetActor = owner;

        ServiceAccountEventType = type;
        ChangedFields = [.. changedFields];

        OccurredAt = occurredAt;
        ActorGuid = actorGuid;
    }

    public static ServiceAccountEvent NewCreatedEvent(Actor owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, ServiceAccountEventType.Created, [], occurredAt, actorGuid);

    public static ServiceAccountEvent NewActivatedEvent(Actor owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, ServiceAccountEventType.Activated, [], occurredAt, actorGuid);

    public static ServiceAccountEvent NewDeactivatedEvent(Actor owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, ServiceAccountEventType.Deactivated, [], occurredAt, actorGuid);

    public static ServiceAccountEvent NewPermissionsChangedEvent(Actor owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, ServiceAccountEventType.PermissionsChanged, [], occurredAt, actorGuid);

    public static ServiceAccountEvent NewPartitionsChangedEvent(Actor owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, ServiceAccountEventType.PartitionsChanged, [], occurredAt, actorGuid);

    public static ServiceAccountEvent NewSecretRotatedEvent(Actor owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, ServiceAccountEventType.SecretRotated, [], occurredAt, actorGuid);

    /// <exception cref="ArgumentException">No field is given.</exception>
    public static ServiceAccountEvent NewEditedEvent(
        Actor owner,
        IReadOnlyList<string> changedFields,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(changedFields);

        if (changedFields.Count == 0)
        {
            throw new ArgumentException("An edit event must name at least one changed field.", nameof(changedFields));
        }

        return new(owner, ServiceAccountEventType.Edited, changedFields, occurredAt, actorGuid);
    }
}
