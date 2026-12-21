using Fargo.Core.Settings;

namespace Fargo.Application.Dtos.Settings;

/// <param name="UpdatedByActorGuid">
/// The actor that set the value. Not a link: the actor may have been deleted since.
/// </param>
public sealed record SettingDto(
    SettingKey Key,
    TimeSpan Value,
    DateTimeOffset UpdatedAt,
    Guid UpdatedByActorGuid
);

public static class SettingDtoMapping
{
    public static SettingDto ToDto(this Setting setting)
        => new(setting.Key, setting.Value, setting.UpdatedAt, setting.UpdatedByActorGuid);
}
