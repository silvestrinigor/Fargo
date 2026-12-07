using Fargo.Core.Events;

namespace Fargo.Application.Dtos.UserGroups;

/// <param name="ActorGuid">
/// The actor that caused the event. The event is not removed with the actor, so the guid may name an actor that no
/// longer exists. It is the system actor for events no authenticated actor caused.
/// </param>
/// <param name="ChangedFields">
/// For an edit, the names of the fields that changed, never their values. Empty for every other type.
/// </param>
public sealed record UserGroupEventDto(
    Guid Guid,
    Guid UserGroupGuid,
    Guid ActorGuid,
    UserGroupEventType EventType,
    DateTimeOffset OccurredAt,
    IReadOnlyList<string> ChangedFields
);

public static class UserGroupEventDtoMapping
{
    public static UserGroupEventDto ToDto(this UserGroupEvent userGroupEvent)
        => new(
            userGroupEvent.Guid,
            userGroupEvent.UserGroupGuid,
            userGroupEvent.ActorGuid,
            userGroupEvent.UserGroupEventType,
            userGroupEvent.OccurredAt,
            userGroupEvent.ChangedFields);
}
