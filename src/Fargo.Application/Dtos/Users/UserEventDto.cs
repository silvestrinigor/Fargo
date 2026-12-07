using Fargo.Core.Events;

namespace Fargo.Application.Dtos.Users;

/// <param name="ActorGuid">
/// The actor that caused the event. The event is not removed with the actor, so the guid may name an actor that no
/// longer exists. It is the system actor for events no authenticated actor caused.
/// </param>
/// <param name="ChangedFields">
/// For an edit, the names of the fields that changed, never their values. Empty for every other type.
/// </param>
public sealed record UserEventDto(
    Guid Guid,
    Guid UserGuid,
    Guid ActorGuid,
    UserEventType EventType,
    DateTimeOffset OccurredAt,
    IReadOnlyList<string> ChangedFields
);

public static class UserEventDtoMapping
{
    public static UserEventDto ToDto(this UserEvent userEvent)
        => new(
            userEvent.Guid,
            userEvent.UserGuid,
            userEvent.ActorGuid,
            userEvent.UserEventType,
            userEvent.OccurredAt,
            userEvent.ChangedFields);
}
