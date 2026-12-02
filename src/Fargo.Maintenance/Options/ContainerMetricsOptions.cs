using System.ComponentModel.DataAnnotations;

namespace Fargo.Maintenance.Options;

/// <summary>
/// How often the stored mass of container contents is brought up to date.
/// </summary>
public sealed class ContainerMetricsOptions
{
    public const string SectionName = "Maintenance:ContainerMetrics";

    /// <summary>
    /// How often the containers that something changed in are recalculated. It is also how stale a stored figure can
    /// be, although a read calculates a container that is waiting for it on the spot.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan Interval { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Containers recalculated per transaction.
    /// </summary>
    [Range(1, 10_000)]
    public int BatchSize { get; set; } = 500;

    /// <summary>
    /// How often every container is recalculated, to repair a figure that was missed. Not run at startup.
    /// </summary>
    [Range(typeof(TimeSpan), "00:01:00", "30.00:00:00")]
    public TimeSpan ReconcileInterval { get; set; } = TimeSpan.FromHours(6);
}
