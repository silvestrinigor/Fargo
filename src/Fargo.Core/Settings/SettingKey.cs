namespace Fargo.Core.Settings;

/// <summary>
/// The settings an administrator can change at run time. Every value is a duration.
/// </summary>
public enum SettingKey : short
{
    /// <summary>
    /// How long events are kept. Set without a scope it applies to every kind of event; set with an
    /// <see cref="Events.EventType"/> scope it applies to that kind and wins over the general value. Stock events of
    /// event-tracked articles are compacted into opening balances instead of deleted.
    /// </summary>
    EventRetention = 1,

    /// <summary>
    /// How long audit logs are kept. Takes no scope.
    /// </summary>
    AuditLogRetention = 2,
}
