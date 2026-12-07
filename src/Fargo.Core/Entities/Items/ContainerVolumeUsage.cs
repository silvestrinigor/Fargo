using UnitsNet;

namespace Fargo.Core.Entities.Items;

/// <summary>
/// The volume used in a container against its maximum volume.
/// </summary>
/// <param name="Maximum"><see langword="null"/> when the container has no maximum volume.</param>
public sealed record ContainerVolumeUsage(Volume Used, Volume? Maximum)
{
    /// <summary>
    /// The used volume as a percentage of the maximum, above 100 when the container is over its maximum.
    /// <see langword="null"/> when there is no maximum volume.
    /// </summary>
    public double? UtilizationPercentage
        => Maximum is { } maximum && maximum.CubicMillimeters > 0
            ? Used.CubicMillimeters / maximum.CubicMillimeters * 100
            : null;
}
