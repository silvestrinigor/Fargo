namespace Fargo.Infrastructure.Outbox;

/// <summary>
/// Which events are written to the outbox. Every event is written unless it is listed here.
/// </summary>
public sealed class OutboxEventOptions
{
    public const string SectionName = "OutboxEvents";

    /// <summary>
    /// Event types not to publish, for example <c>item.moved</c>, or every event of an entity with <c>item.*</c>.
    /// A disabled event is never written, so enabling it again does not send the past ones.
    /// </summary>
    public IList<string> DisabledEventTypes { get; init; } = [];

    public bool IsEnabled(string eventType)
    {
        ArgumentNullException.ThrowIfNull(eventType);

        foreach (var disabled in DisabledEventTypes)
        {
            if (string.Equals(disabled, eventType, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (disabled.EndsWith(".*", StringComparison.Ordinal)
                && eventType.StartsWith(disabled[..^1], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }
}
