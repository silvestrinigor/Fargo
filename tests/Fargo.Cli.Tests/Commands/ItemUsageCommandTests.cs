using Fargo.Cli.Commands.Items;

namespace Fargo.Cli.Tests.Commands;

public class ItemUsageCommandTests
{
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
