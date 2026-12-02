using UnitsNet;

namespace Fargo.Core.Entities.Items;

/// <summary>
/// The floor space used in a container against its maximum area.
/// </summary>
/// <param name="Maximum"><see langword="null"/> when the container has no maximum area.</param>
public sealed record ContainerAreaUsage(Area Used, Area? Maximum)
{
    /// <summary>
    /// The used area as a percentage of the maximum, above 100 when the container is over its maximum.
    /// <see langword="null"/> when there is no maximum area.
    /// </summary>
    public double? UtilizationPercentage
        => Maximum is { } maximum && maximum.SquareMillimeters > 0
            ? Used.SquareMillimeters / maximum.SquareMillimeters * 100
            : null;
}