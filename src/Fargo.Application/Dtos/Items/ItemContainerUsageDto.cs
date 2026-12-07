using Fargo.Core.Entities.Items;
using UnitsNet;

namespace Fargo.Application.Dtos.Items;

/// <param name="Mass">The mass used against the maximum mass of the container.</param>
/// <param name="Volume">
/// The volume used against the maximum volume of the container: the volumes of what is directly inside it.
/// </param>
/// <param name="ContainsItemsWithoutMass">
/// Whether something inside the container, at any depth, has no known mass. It counts as zero in
/// <paramref name="Mass"/>, so the used mass is then a lower bound.
/// </param>
/// <param name="ContainsItemsWithoutVolume">
/// Whether something directly inside the container has no volume (its article lacks a dimension). It
/// counts as zero in <paramref name="Volume"/>, so the used volume is then a lower bound.
/// </param>
/// <param name="CalculatedAt">When the oldest stored figure behind the result was calculated.</param>
public sealed record ItemContainerUsageDto(
    Guid ContainerGuid,
    ItemContainerMassUsageDto Mass,
    ItemContainerVolumeUsageDto Volume,
    bool ContainsItemsWithoutMass,
    bool ContainsItemsWithoutVolume,
    DateTimeOffset CalculatedAt
);

/// <param name="Used">In the unit of <paramref name="Maximum"/>, or in kilograms without a maximum.</param>
/// <param name="Maximum"><see langword="null"/> when the container has no maximum mass.</param>
/// <param name="UtilizationPercentage">
/// Above 100 when the container is over its maximum. <see langword="null"/> without a maximum.
/// </param>
public sealed record ItemContainerMassUsageDto(Mass Used, Mass? Maximum, double? UtilizationPercentage)
{
    public static ItemContainerMassUsageDto From(ContainerMassUsage usage)
    {
        ArgumentNullException.ThrowIfNull(usage);

        var unit = usage.Maximum?.Unit ?? UnitsNet.Units.MassUnit.Kilogram;

        return new ItemContainerMassUsageDto(usage.Used.ToUnit(unit), usage.Maximum, usage.UtilizationPercentage);
    }
}

/// <param name="Used">In the unit of <paramref name="Maximum"/>, or in cubic meters without a maximum.</param>
/// <param name="Maximum"><see langword="null"/> when the container has no maximum volume.</param>
/// <param name="UtilizationPercentage">
/// Above 100 when the container is over its maximum. <see langword="null"/> without a maximum.
/// </param>
public sealed record ItemContainerVolumeUsageDto(Volume Used, Volume? Maximum, double? UtilizationPercentage)
{
    public static ItemContainerVolumeUsageDto From(ContainerVolumeUsage usage)
    {
        ArgumentNullException.ThrowIfNull(usage);

        var unit = usage.Maximum?.Unit ?? UnitsNet.Units.VolumeUnit.CubicMeter;

        return new ItemContainerVolumeUsageDto(usage.Used.ToUnit(unit), usage.Maximum, usage.UtilizationPercentage);
    }
}
