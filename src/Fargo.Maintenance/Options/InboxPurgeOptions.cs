using System.ComponentModel.DataAnnotations;

namespace Fargo.Maintenance.Options;

public sealed class InboxPurgeOptions
{
    public const string SectionName = "Maintenance:Inbox";

    /// <summary>
    /// How long a processed or failed inbox message is kept, counted from when it was received. Messages still
    /// received (being retried) are never deleted. Keep it longer than a producer can redeliver a message, because a
    /// message id is only recognized as a duplicate while its row exists.
    /// </summary>
    [Range(typeof(TimeSpan), "00:01:00", "3650.00:00:00")]
    public TimeSpan Retention { get; set; } = TimeSpan.FromDays(7);

    [Range(typeof(TimeSpan), "00:00:01", "1.00:00:00")]
    public TimeSpan PurgeInterval { get; set; } = TimeSpan.FromHours(1);
}
