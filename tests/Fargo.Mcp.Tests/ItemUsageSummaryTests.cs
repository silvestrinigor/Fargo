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
                Used = "1.25 kg",
                Maximum = "2 kg",
                UtilizationPercentage = 62.5,
            },
            Volume = new ItemContainerVolumeUsageDto
            {
                Used = "3 m3",
                Maximum = "4 m3",
                UtilizationPercentage = 75,
            },
            ContainsItemsWithoutMass = true,
            ContainsItemsWithoutVolume = true,
            CalculatedAt = CalculatedAt,
        }.ToSummary();

        Assert.Equal(container, summary.ContainerGuid);
        Assert.Equal("1.25 kg", summary.Mass!.Used);
        Assert.Equal("2 kg", summary.Mass.Maximum);
        Assert.Equal(62.5, summary.Mass.UtilizationPercentage);
        Assert.True(summary.ContainsItemsWithoutMass);
        Assert.Equal("3 m3", summary.Volume!.Used);
        Assert.Equal("4 m3", summary.Volume.Maximum);
        Assert.Equal(75, summary.Volume.UtilizationPercentage);
        Assert.True(summary.ContainsItemsWithoutVolume);
        Assert.Equal(CalculatedAt, summary.CalculatedAt);
    }

    [Fact]
    public void ToSummary_ShouldCarryTheBandsAndMassesOfAItemEvent()
    {
        var container = Guid.NewGuid();

        var summary = new ItemEventDto
        {
            Guid = Guid.NewGuid(),
            ItemGuid = container,
            EventType = 1,
            PreviousBand = 1,
            NewBand = 2,
            UsedMass = "8.5 kg",
            MaxMass = "10 kg",
            OccurredAt = CalculatedAt,
        }.ToSummary();

        Assert.Equal(container, summary.ItemGuid);
        Assert.Equal(1, summary.PreviousBand);
        Assert.Equal(2, summary.NewBand);
        Assert.Equal("8.5 kg", summary.UsedMass);
        Assert.Equal("10 kg", summary.MaxMass);
    }

    [Fact]
    public void ToSummary_ShouldLeaveTheMaximumAndPercentageNull_WithoutAMaximum()
    {
        var summary = new ItemContainerUsageDto
        {
            ContainerGuid = Guid.NewGuid(),
            Mass = new ItemContainerMassUsageDto { Used = "3 kg" },
            ContainsItemsWithoutMass = false,
        }.ToSummary();

        Assert.Null(summary.Mass!.Maximum);
        Assert.Null(summary.Mass.UtilizationPercentage);
    }
}
