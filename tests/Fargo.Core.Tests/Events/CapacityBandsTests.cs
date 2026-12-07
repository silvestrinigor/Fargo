using Fargo.Core.Events;

namespace Fargo.Core.Tests.Events;

public class CapacityBandsTests
{
    [Theory]
    [InlineData(0, CapacityBand.None)]
    [InlineData(49.99, CapacityBand.None)]
    [InlineData(50, CapacityBand.Half)]
    [InlineData(79.99, CapacityBand.Half)]
    [InlineData(80, CapacityBand.High)]
    [InlineData(89.99, CapacityBand.High)]
    [InlineData(90, CapacityBand.Critical)]
    [InlineData(99.99, CapacityBand.Critical)]
    [InlineData(100, CapacityBand.Reached)]
    [InlineData(100.01, CapacityBand.Exceeded)]
    [InlineData(250, CapacityBand.Exceeded)]
    public void Of_ShouldPlaceAUtilizationInItsBand(double utilization, CapacityBand expected)
    {
        Assert.Equal(expected, CapacityBands.Of(utilization));
    }

    [Theory]
    [InlineData(CapacityBand.None, 50, CapacityBand.Half)]
    [InlineData(CapacityBand.None, 100.5, CapacityBand.Exceeded)]
    [InlineData(CapacityBand.Half, 80, CapacityBand.High)]
    [InlineData(CapacityBand.High, 95, CapacityBand.Critical)]
    [InlineData(CapacityBand.Critical, 100, CapacityBand.Reached)]
    [InlineData(CapacityBand.Reached, 101, CapacityBand.Exceeded)]
    public void Next_ShouldReportAHigherBandAtOnce(CapacityBand previous, double utilization, CapacityBand expected)
    {
        Assert.Equal(expected, CapacityBands.Next(previous, utilization));
    }

    [Theory]
    [InlineData(CapacityBand.Half, 49.9, CapacityBand.Half)]
    [InlineData(CapacityBand.Half, 48, CapacityBand.Half)]
    [InlineData(CapacityBand.Half, 47.99, CapacityBand.None)]
    [InlineData(CapacityBand.High, 79, CapacityBand.High)]
    [InlineData(CapacityBand.High, 78, CapacityBand.High)]
    [InlineData(CapacityBand.High, 77.99, CapacityBand.Half)]
    [InlineData(CapacityBand.Critical, 88, CapacityBand.Critical)]
    [InlineData(CapacityBand.Critical, 87.99, CapacityBand.High)]
    [InlineData(CapacityBand.Reached, 98, CapacityBand.Reached)]
    [InlineData(CapacityBand.Reached, 97.99, CapacityBand.Critical)]
    [InlineData(CapacityBand.Exceeded, 100, CapacityBand.Exceeded)]
    [InlineData(CapacityBand.Exceeded, 98, CapacityBand.Exceeded)]
    [InlineData(CapacityBand.Exceeded, 97.99, CapacityBand.Critical)]
    public void Next_ShouldLeaveABandOnlyWhenTwoPointsBelowItsThreshold(
        CapacityBand previous, double utilization, CapacityBand expected)
    {
        Assert.Equal(expected, CapacityBands.Next(previous, utilization));
    }

    [Theory]
    [InlineData(CapacityBand.Critical, 10, CapacityBand.None)]
    [InlineData(CapacityBand.Exceeded, 60, CapacityBand.Half)]
    public void Next_ShouldFallStraightToTheBandOfTheUtilization_WhenFarBelow(
        CapacityBand previous, double utilization, CapacityBand expected)
    {
        Assert.Equal(expected, CapacityBands.Next(previous, utilization));
    }

    [Theory]
    [InlineData(CapacityBand.None)]
    [InlineData(CapacityBand.Half)]
    [InlineData(CapacityBand.High)]
    [InlineData(CapacityBand.Critical)]
    [InlineData(CapacityBand.Reached)]
    [InlineData(CapacityBand.Exceeded)]
    public void Next_ShouldKeepTheBand_WhenTheUtilizationDoesNotMove(CapacityBand band)
    {
        Assert.Equal(band, CapacityBands.Next(band, CapacityBands.Threshold(band) + (band == CapacityBand.Exceeded ? 1 : 0)));
    }
}
