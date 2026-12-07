namespace Fargo.Core.Events;

/// <summary>
/// How full a container is, against its maximum mass.
/// </summary>
/// <remarks>
/// Stored in the database and in the <c>capacity_bands</c> reference table, so the values are append-only. See
/// <see cref="CapacityBands"/> for the thresholds.
/// </remarks>
public enum CapacityBand : short
{
    /// <summary>
    /// Under half of the maximum mass, or no maximum mass.
    /// </summary>
    None = 0,

    /// <summary>
    /// At least 50%.
    /// </summary>
    Half = 1,

    /// <summary>
    /// At least 80%: high utilization.
    /// </summary>
    High = 2,

    /// <summary>
    /// At least 90%: critical utilization.
    /// </summary>
    Critical = 3,

    /// <summary>
    /// 100%: capacity reached.
    /// </summary>
    Reached = 4,

    /// <summary>
    /// Above 100%: capacity exceeded.
    /// </summary>
    Exceeded = 5,
}
