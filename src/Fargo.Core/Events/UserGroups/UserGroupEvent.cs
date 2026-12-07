using Fargo.Core.Entities.UserGroups;

namespace Fargo.Core.Events;

/// <summary>
/// Something that happened to a user group. Append-only history owned by the user group: deleting it
/// deletes its events, so there is no deletion event.
/// </summary>
/// <remarks>
/// Changing the members of a group is recorded on each user, as a user groups change.
/// </remarks>
public class UserGroupEvent : Event
{
    public Guid UserGroupGuid { get; private init; }

    public UserGroup UserGroup { get; private init; }

    public UserGroupEventType UserGroupEventType { get; private init; }

    /// <summary>
    /// For <see cref="UserGroupEventType.Edited"/>, the names of the fields that changed (never their values).
    /// Empty for every other type.
    /// </summary>
    public string[] ChangedFields { get; private init; } = [];

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    // Required by EF Core.
    private UserGroupEvent() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

    private UserGroupEvent(
        UserGroup owner,
        UserGroupEventType type,
        IReadOnlyList<string> changedFields,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(owner);

        EventType = EventType.UserGroup;

        UserGroupGuid = owner.Guid;
        UserGroup = owner;

        UserGroupEventType = type;
        ChangedFields = [.. changedFields];

        OccurredAt = occurredAt;
        ActorGuid = actorGuid;
    }

    public static UserGroupEvent NewCreatedEvent(UserGroup owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, UserGroupEventType.Created, [], occurredAt, actorGuid);

    public static UserGroupEvent NewActivatedEvent(UserGroup owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, UserGroupEventType.Activated, [], occurredAt, actorGuid);

    public static UserGroupEvent NewDeactivatedEvent(UserGroup owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, UserGroupEventType.Deactivated, [], occurredAt, actorGuid);

    public static UserGroupEvent NewPermissionsChangedEvent(UserGroup owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, UserGroupEventType.PermissionsChanged, [], occurredAt, actorGuid);

    public static UserGroupEvent NewPartitionsChangedEvent(UserGroup owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, UserGroupEventType.PartitionsChanged, [], occurredAt, actorGuid);

    public static UserGroupEvent NewParentChangedEvent(UserGroup owner, DateTimeOffset occurredAt, Guid actorGuid)
        => new(owner, UserGroupEventType.ParentChanged, [], occurredAt, actorGuid);

    /// <exception cref="ArgumentException">No field is given.</exception>
    public static UserGroupEvent NewEditedEvent(
        UserGroup owner,
        IReadOnlyList<string> changedFields,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(changedFields);

        if (changedFields.Count == 0)
        {
            throw new ArgumentException("An edit event must name at least one changed field.", nameof(changedFields));
        }

        return new(owner, UserGroupEventType.Edited, changedFields, occurredAt, actorGuid);
    }
}
