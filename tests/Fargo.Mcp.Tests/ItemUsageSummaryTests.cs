using Fargo.Client.Models;
using Fargo.Mcp.Tools;

namespace Fargo.Mcp.Tests;

public class ItemUsageSummaryTests
{
    private static readonly DateTimeOffset CalculatedAt = new(2026, 3, 1, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ToSummary_ShouldCarryTheMassesThePercentageAndTheFlags()
    {
        var container = Guid.NewGuid();

        var summary = new ItemContainerUsageDto
        {
            ContainerGuid = container,
            Mass = new ItemContainerMassUsageDto
            {
                Used = new Mass { Value = 1.25, Unit = "kg" },
                Maximum = new Mass { Value = 2, Unit = "kg" },
                UtilizationPercentage = 62.5,
            },
            Area = new ItemContainerAreaUsageDto
            {
                Used = new Area { Value = 3, Unit = "m2" },
                Maximum = new Area { Value = 4, Unit = "m2" },
                UtilizationPercentage = 75,
            },
            ContainsItemsWithoutMass = true,
            ContainsItemsWithoutArea = true,
            CalculatedAt = CalculatedAt,
        }.ToSummary();

        Assert.Equal(container, summary.ContainerGuid);
        Assert.Equal(new MassSummary(1.25, "kg"), summary.Mass!.Used);
        Assert.Equal(new MassSummary(2, "kg"), summary.Mass.Maximum);
        Assert.Equal(62.5, summary.Mass.UtilizationPercentage);
        Assert.True(summary.ContainsItemsWithoutMass);
        Assert.Equal(new AreaSummary(3, "m2"), summary.Area!.Used);
        Assert.Equal(new AreaSummary(4, "m2"), summary.Area.Maximum);
        Assert.Equal(75, summary.Area.UtilizationPercentage);
        Assert.True(summary.ContainsItemsWithoutArea);
        Assert.Equal(CalculatedAt, summary.CalculatedAt);
    }

    [Fact]
    public void ToSummary_ShouldCarryTheBandsAndMassesOfAContainerEvent()
    {
        var container = Guid.NewGuid();

        var summary = new ContainerEventDto
        {
            Guid = Guid.NewGuid(),
            ContainerGuid = container,
            EventType = 1,
            PreviousBand = 1,
            NewBand = 2,
            UsedMass = new Mass { Value = 8.5, Unit = "kg" },
            MaxMass = new Mass { Value = 10, Unit = "kg" },
            OccurredAt = CalculatedAt,
        }.ToSummary();

        Assert.Equal(container, summary.ContainerGuid);
        Assert.Equal(1, summary.PreviousBand);
        Assert.Equal(2, summary.NewBand);
        Assert.Equal(new MassSummary(8.5, "kg"), summary.UsedMass);
        Assert.Equal(new MassSummary(10, "kg"), summary.MaxMass);
    }

    [Fact]
    public void ToSummary_ShouldLeaveTheMaximumAndPercentageNull_WithoutAMaximum()
    {
        var summary = new ItemContainerUsageDto
        {
            ContainerGuid = Guid.NewGuid(),
            Mass = new ItemContainerMassUsageDto { Used = new Mass { Value = 3, Unit = "kg" } },
            ContainsItemsWithoutMass = false,
        }.ToSummary();

        Assert.Null(summary.Mass!.Maximum);
        Assert.Null(summary.Mass.UtilizationPercentage);
    }
}
