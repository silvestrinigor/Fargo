using Fargo.Cli.Commands.Items;
using Fargo.Client.Models;

namespace Fargo.Cli.Tests.Commands;

public class ItemUsageCommandTests
{
    [Fact]
    public void FormatMass_ShouldShowTheValueAndItsUnit()
    {
        Assert.Equal("1250.5 g", ItemUsageCommand.FormatMass(new Mass { Value = 1250.5, Unit = "g" }));
    }

    [Fact]
    public void FormatMass_ShouldBeEmptyWithoutAValue()
    {
        Assert.Null(ItemUsageCommand.FormatMass(null));
        Assert.Null(ItemUsageCommand.FormatMass(new Mass { Unit = "kg" }));
    }

    [Fact]
    public void FormatMeasure_ShouldShowTheVolumeAndItsUnit()
    {
        Assert.Equal("2.5 m3", ItemUsageCommand.FormatMeasure(new Volume { Value = 2.5, Unit = "m3" }));
        Assert.Null(ItemUsageCommand.FormatMeasure((Volume?)null));
    }

    [Theory]
    [InlineData(62.5, "62.5%")]
    [InlineData(150, "150%")]
    [InlineData(33.3333, "33.33%")]
    public void FormatPercentage_ShouldKeepTwoDecimalsAtMost(double value, string expected)
    {
        Assert.Equal(expected, ItemUsageCommand.FormatPercentage(value));
    }

    [Fact]
    public void FormatPercentage_ShouldBeEmptyWithoutAMaximum()
    {
        Assert.Null(ItemUsageCommand.FormatPercentage(null));
    }
}
