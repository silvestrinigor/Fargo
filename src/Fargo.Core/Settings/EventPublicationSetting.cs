using Fargo.Core.Common;

namespace Fargo.Core.Settings;

/// <summary>
/// Overrides whether one integration-event routing key is written to the outbox. Event storage in the domain tables is
/// unaffected. The absence of a row means enabled.
/// </summary>
public sealed class EventPublicationSetting
{
    public const int EventTypeMaxLength = 100;

    public string EventType { get; private init; }

    public bool IsEnabled { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>
    /// Not a foreign key: the setting stays when the actor is deleted.
    /// </summary>
    public Guid UpdatedByActorGuid { get; private set; }

    // Required by EF Core.
#pragma warning disable CS8618
    private EventPublicationSetting() { }
#pragma warning restore CS8618

    private EventPublicationSetting(string eventType)
    {
        EventType = ValidateEventType(eventType);
    }

    public static EventPublicationSetting New(
        string eventType,
        bool isEnabled,
        DateTimeOffset updatedAt,
        Guid updatedByActorGuid)
    {
        var setting = new EventPublicationSetting(eventType);
        setting.Change(isEnabled, updatedAt, updatedByActorGuid);
        return setting;
    }

    public void Change(bool isEnabled, DateTimeOffset updatedAt, Guid updatedByActorGuid)
    {
        IsEnabled = isEnabled;
        UpdatedAt = updatedAt;
        UpdatedByActorGuid = updatedByActorGuid;
    }

    private static string ValidateEventType(string eventType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventType);

        if (eventType.Length > EventTypeMaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(eventType), eventType.Length, $"Event type cannot exceed {EventTypeMaxLength} characters.");
        }

        return eventType;
    }
}
