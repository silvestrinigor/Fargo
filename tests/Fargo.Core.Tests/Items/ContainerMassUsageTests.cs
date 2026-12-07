using Fargo.Core.Entities.Items;
using UnitsNet;

namespace Fargo.Core.Tests.Items;

public class ContainerMassUsageTests
{
    [Fact]
    public void Utilization_IsTheUsedMassOverTheMaximum_InAnyUnit()
    {
        var usage = new ContainerMassUsage(Mass.FromGrams(1250.5), Mass.FromKilograms(2));

        Assert.Equal(62.525, usage.UtilizationPercentage!.Value, 6);
    }

    [Fact]
    public void Utilization_IsAboveOneHundred_WhenTheContainerIsOverItsMaximum()
    {
        var usage = new ContainerMassUsage(Mass.FromKilograms(3), Mass.FromKilograms(2));

        Assert.Equal(150, usage.UtilizationPercentage!.Value, 6);
    }

    [Fact]
    public void Utilization_IsNull_WithoutAMaximum()
    {
        Assert.Null(new ContainerMassUsage(Mass.FromKilograms(3), null).UtilizationPercentage);
    }
}
