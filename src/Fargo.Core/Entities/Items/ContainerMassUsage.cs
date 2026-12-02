using UnitsNet;

namespace Fargo.Core.Entities.Items;

/// <summary>
/// The mass used in a container against its maximum mass.
/// </summary>
/// <param name="Maximum"><see langword="null"/> when the container has no maximum mass.</param>
public sealed record ContainerMassUsage(Mass Used, Mass? Maximum)
{
    /// <summary>
    /// The used mass as a percentage of the maximum, above 100 when the container is over its maximum.
    /// <see langword="null"/> when there is no maximum mass.
    /// </summary>
    public double? UtilizationPercentage
        => Maximum is { } maximum && maximum.Grams > 0 ? Used.Grams / maximum.Grams * 100 : null;
}
