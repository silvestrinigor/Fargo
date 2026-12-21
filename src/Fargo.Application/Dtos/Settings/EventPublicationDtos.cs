namespace Fargo.Application.Dtos.Settings;

/// <summary>
/// Whether one integration-event routing key is written to the outbox. Domain events are always stored regardless.
/// </summary>
public sealed record EventPublicationSettingDto(
    string EventType,
    bool IsEnabled,
    DateTimeOffset? UpdatedAt = null,
    Guid? UpdatedByActorGuid = null
);

public sealed record EventPublicationSetDto(bool IsEnabled);
