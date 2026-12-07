using Fargo.Core.Events;

namespace Fargo.Application.Dtos.ServiceAccounts;

/// <param name="ActorGuid">
/// The actor that caused the event. The event is not removed with the actor, so the guid may name an actor that no
/// longer exists. It is the system actor for events no authenticated actor caused.
/// </param>
/// <param name="ChangedFields">
/// For an edit, the names of the fields that changed, never their values. Empty for every other type.
/// </param>
public sealed record ServiceAccountEventDto(
    Guid Guid,
    Guid ServiceAccountGuid,
    Guid ActorGuid,
    ServiceAccountEventType EventType,
    DateTimeOffset OccurredAt,
    IReadOnlyList<string> ChangedFields
);

public static class ServiceAccountEventDtoMapping
{
    public static ServiceAccountEventDto ToDto(this ServiceAccountEvent serviceAccountEvent)
        => new(
            serviceAccountEvent.Guid,
            serviceAccountEvent.ServiceAccountGuid,
            serviceAccountEvent.ActorGuid,
            serviceAccountEvent.ServiceAccountEventType,
            serviceAccountEvent.OccurredAt,
            serviceAccountEvent.ChangedFields);
}
