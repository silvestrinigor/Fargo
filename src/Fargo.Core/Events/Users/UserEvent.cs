using Fargo.Core.Entities.Actors;

namespace Fargo.Core.Events;

/// <summary>
/// Something that happened to a user. Append-only history owned by the user's actor: deleting it
/// deletes its events, so there is no deletion event.
/// </summary>
/// <remarks>
/// The event belongs to the user's actor row, so it is deleted when the user is deleted. Passwords and hashes are never recorded.
/// </remarks>
public class UserEvent : Event
{
    public Guid UserGuid { get; private init; }

    public Actor TargetActor { get; private init; }

    public UserEventType UserEventType { get; private init; }

    /// <summary>
    /// For <see cref="UserEventType.Edited"/>, the names of the fields that changed (never their values).
    /// Empty for every other type.
    /// </summary>
    public string[] ChangedFields { get; private init; } = [];

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    // Required by EF Core.
    private UserEvent() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

    private UserEvent(
        Actor owner,
        UserEventType type,
        IReadOnlyList<string> changedFields,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(owner);

        EventType = EventType.User;

        UserGuid = owner.Guid;
        TargetActor = owner;

        UserEventType = type;
        ChangedFields = [.. changedFields];

        OccurredAt = occurredAt;
        ActorGuid = actorGuid;
    }

    public static UserEvent NewCreatedEvent(Actor owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, UserEventType.Created, [], occurredAt, actorGuid);

    public static UserEvent NewActivatedEvent(Actor owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, UserEventType.Activated, [], occurredAt, actorGuid);

    public static UserEvent NewDeactivatedEvent(Actor owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, UserEventType.Deactivated, [], occurredAt, actorGuid);

    public static UserEvent NewPermissionsChangedEvent(Actor owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, UserEventType.PermissionsChanged, [], occurredAt, actorGuid);

    public static UserEvent NewUserGroupsChangedEvent(Actor owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, UserEventType.UserGroupsChanged, [], occurredAt, actorGuid);

    public static UserEvent NewPartitionsChangedEvent(Actor owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, UserEventType.PartitionsChanged, [], occurredAt, actorGuid);

    public static UserEvent NewPasswordResetEvent(Actor owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, UserEventType.PasswordReset, [], occurredAt, actorGuid);

    public static UserEvent NewPasswordExpirationChangedEvent(Actor owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, UserEventType.PasswordExpirationChanged, [], occurredAt, actorGuid);

    /// <exception cref="ArgumentException">No field is given.</exception>
    public static UserEvent NewEditedEvent(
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

        return new(owner, UserEventType.Edited, changedFields, occurredAt, actorGuid);
    }
}
