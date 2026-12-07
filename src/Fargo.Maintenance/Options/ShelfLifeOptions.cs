using System.ComponentModel.DataAnnotations;

namespace Fargo.Maintenance.Options;

/// <summary>
/// How often the items whose shelf life ended are reported.
/// </summary>
public sealed class ShelfLifeOptions
{
    public const string SectionName = "Maintenance:ShelfLife";

    /// <summary>
    /// How often the expired items are looked for. An item is reported up to this long after its shelf life ended.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:01", "1.00:00:00")]
    public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Items reported per transaction.
    /// </summary>
    [Range(1, 10_000)]
    public int BatchSize { get; set; } = 500;
}
