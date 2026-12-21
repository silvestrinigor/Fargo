namespace Fargo.Web.Settings;

public sealed record RetentionSetting(int Key, double? Days, DateTimeOffset? UpdatedAt, Guid? UpdatedByActorGuid);

public sealed record EventPublicationRow(
    string EventType,
    bool IsEnabled,
    DateTimeOffset? UpdatedAt,
    Guid? UpdatedByActorGuid);

public sealed record SystemSettingsData(
    RetentionSetting AuditLogRetention,
    RetentionSetting StockEventRetention,
    IReadOnlyList<EventPublicationRow> EventPublication);
