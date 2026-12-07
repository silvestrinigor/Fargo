using Fargo.Core.Common;
using Fargo.Core.Events;

namespace Fargo.Core.Settings;

/// <summary>
/// The value of a <see cref="SettingKey"/>, optionally for a <see cref="Scope"/>. A key with no row is off.
/// </summary>
public sealed class Setting
{
    /// <summary>
    /// The shortest retention allowed. It keeps a mistyped value from deleting data that is minutes old, and it keeps
    /// the cutoff of a retention run at least a day behind the clock, so events dated now are never compacted.
    /// </summary>
    public static readonly TimeSpan MinimumRetention = TimeSpan.FromDays(1);

    /// <summary>
    /// The longest retention allowed, a hundred years.
    /// </summary>
    public static readonly TimeSpan MaximumRetention = TimeSpan.FromDays(36500);

    public Guid Guid { get; private init; } = Guid.NewGuid();

    public SettingKey Key { get; private init; }

    /// <summary>
    /// The kind of event an <see cref="SettingKey.EventRetention"/> value applies to. <see langword="null"/> for the
    /// general value and for keys without scopes.
    /// </summary>
    public EventType? Scope { get; private init; }

    public TimeSpan Value { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>
    /// Not a foreign key: the setting stays when the actor is deleted.
    /// </summary>
    public Guid UpdatedByActorGuid { get; private set; }

    // Required by EF Core.
    private Setting() { }

    private Setting(SettingKey key, EventType? scope)
    {
        Key = key;
        Scope = scope;
    }

    /// <summary>
    /// The event retention that applies to <paramref name="eventType"/>: its scoped value, else the general one, else
    /// <see langword="null"/> (keep forever).
    /// </summary>
    public static TimeSpan? EffectiveEventRetention(IEnumerable<Setting> settings, EventType eventType)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var retentions = settings.Where(s => s.Key == SettingKey.EventRetention).ToList();

        return retentions.FirstOrDefault(s => s.Scope == eventType)?.Value
            ?? retentions.FirstOrDefault(s => s.Scope is null)?.Value;
    }

    /// <summary>
    /// The audit log retention, or <see langword="null"/> (keep forever).
    /// </summary>
    public static TimeSpan? EffectiveAuditLogRetention(IEnumerable<Setting> settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return settings.FirstOrDefault(s => s.Key == SettingKey.AuditLogRetention && s.Scope is null)?.Value;
    }

    /// <exception cref="FargoCoreException">See <see cref="Validate"/>.</exception>
    public static Setting New(
        SettingKey key,
        EventType? scope,
        TimeSpan value,
        DateTimeOffset updatedAt,
        Guid updatedByActorGuid)
    {
        var setting = new Setting(key, scope);

        setting.Change(value, updatedAt, updatedByActorGuid);

        return setting;
    }

    /// <exception cref="FargoCoreException">See <see cref="Validate"/>.</exception>
    public void Change(TimeSpan value, DateTimeOffset updatedAt, Guid updatedByActorGuid)
    {
        Validate(Key, Scope, value);

        Value = value;
        UpdatedAt = updatedAt;
        UpdatedByActorGuid = updatedByActorGuid;
    }

    /// <exception cref="FargoCoreException">
    /// The key is unknown, the key takes no scope but one is given, the scope is unknown, or the value is outside
    /// <see cref="MinimumRetention"/> and <see cref="MaximumRetention"/>.
    /// </exception>
    public static void Validate(SettingKey key, EventType? scope, TimeSpan value)
    {
        ValidateScope(key, scope);

        if (value < MinimumRetention || value > MaximumRetention)
        {
            throw new FargoCoreException(
                $"The value of {key} must be between {MinimumRetention.TotalDays:0} and {MaximumRetention.TotalDays:0} days.",
                FargoErrorType.InvalidOperation);
        }
    }

    /// <exception cref="FargoCoreException">
    /// The key is unknown, the key takes no scope but one is given, or the scope is unknown.
    /// </exception>
    public static void ValidateScope(SettingKey key, EventType? scope)
    {
        if (!Enum.IsDefined(key))
        {
            throw new FargoCoreException($"Unknown setting key '{key}'.", FargoErrorType.InvalidOperation);
        }

        if (scope is { } eventType && !Enum.IsDefined(eventType))
        {
            throw new FargoCoreException($"Unknown event type '{eventType}'.", FargoErrorType.InvalidOperation);
        }

        if (key != SettingKey.EventRetention && scope is not null)
        {
            throw new FargoCoreException($"{key} takes no scope.", FargoErrorType.InvalidOperation);
        }
    }
}
