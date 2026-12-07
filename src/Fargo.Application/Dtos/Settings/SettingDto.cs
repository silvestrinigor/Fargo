using Fargo.Core.Events;
using Fargo.Core.Settings;

namespace Fargo.Application.Dtos.Settings;

/// <param name="Scope">
/// The kind of event an event retention applies to, or <see langword="null"/> for the general value.
/// </param>
/// <param name="UpdatedByActorGuid">
/// The actor that set the value. Not a link: the actor may have been deleted since.
/// </param>
public sealed record SettingDto(
    SettingKey Key,
    EventType? Scope,
    TimeSpan Value,
    DateTimeOffset UpdatedAt,
    Guid UpdatedByActorGuid
);

public static class SettingDtoMapping
{
    public static SettingDto ToDto(this Setting setting)
        => new(setting.Key, setting.Scope, setting.Value, setting.UpdatedAt, setting.UpdatedByActorGuid);
}
