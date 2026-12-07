using System.ComponentModel.DataAnnotations;

namespace Fargo.Maintenance.Options;

/// <summary>
/// How often event retention runs and how much it deletes per statement. How long events are kept is the
/// <c>EventRetention</c> setting, changed through the API; with no value nothing is deleted.
/// </summary>
public sealed class EventRetentionOptions
{
    public const string SectionName = "Maintenance:EventRetention";

    [Range(typeof(TimeSpan), "00:00:01", "1.00:00:00")]
    public TimeSpan Interval { get; set; } = TimeSpan.FromHours(1);

    /// <summary>
    /// Events deleted per statement, so a large backlog does not hold one long transaction.
    /// </summary>
    [Range(1, 100_000)]
    public int BatchSize { get; set; } = 1000;
}
