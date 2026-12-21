namespace Fargo.Core.Settings;

/// <summary>
/// The run-time retention settings an administrator can change. Every value is a duration. Other events are not kept
/// on a schedule: they are removed only when the entity they belong to is deleted.
/// </summary>
/// <remarks>
/// Stored in the database and in the <c>setting_keys</c> reference table, so a value is never reused for a different
/// setting. 1 was the per-event-type <c>EventRetention</c>, replaced by the dedicated stock-event retention.
/// </remarks>
public enum SettingKey : short
{
    /// <summary>
    /// How long audit logs are kept.
    /// </summary>
    AuditLogRetention = 2,

    /// <summary>
    /// How long the stock events of event-tracked articles are kept before they are compacted into opening balances,
    /// which keeps the stock but loses the per-event detail.
    /// </summary>
    StockEventRetention = 3,
}
