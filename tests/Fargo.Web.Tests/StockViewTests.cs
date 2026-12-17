using Fargo.Web.Items;
using Fargo.Web.Resources;

namespace Fargo.Web.Tests;

public class StockViewTests
{
    [Theory]
    [InlineData(null, 0)]
    [InlineData(0.0, 0)]
    [InlineData(37.5, 37.5)]
    [InlineData(100.0, 100)]
    [InlineData(250.0, 100)]
    [InlineData(-5.0, 0)]
    [InlineData(double.NaN, 0)]
    public void Fill_ShouldStayInsideTheTrack(double? percent, double expected)
        => Assert.Equal(expected, StockView.Fill(percent));

    [Theory]
    [InlineData(null, false)]
    [InlineData(99.9, false)]
    [InlineData(100.0, false)]
    [InlineData(100.1, true)]
    public void IsOver_ShouldBeTrueOnlyAboveTheMaximum(double? percent, bool expected)
        => Assert.Equal(expected, StockView.IsOver(percent));

    [Theory]
    [InlineData(null, StockView.BandNone)]
    [InlineData(0.0, StockView.BandNone)]
    [InlineData(49.9, StockView.BandNone)]
    [InlineData(50.0, StockView.BandHalf)]
    [InlineData(79.9, StockView.BandHalf)]
    [InlineData(80.0, StockView.BandHigh)]
    [InlineData(89.9, StockView.BandHigh)]
    [InlineData(90.0, StockView.BandCritical)]
    [InlineData(99.9, StockView.BandCritical)]
    [InlineData(100.0, StockView.BandReached)]
    [InlineData(100.1, StockView.BandExceeded)]
    [InlineData(400.0, StockView.BandExceeded)]
    public void Band_ShouldFollowTheThresholdsOfTheApi(double? percent, int expected)
        => Assert.Equal(expected, StockView.Band(percent));

    [Theory]
    [InlineData(5, 10, 50)]
    [InlineData(10, 10, 100)]
    [InlineData(0, 10, 0)]
    [InlineData(3, 0, 0)]
    [InlineData(20, 10, 100)]
    [InlineData(-1, 10, 0)]
    public void Share_ShouldBeRelativeToTheLargestLine(double count, double largest, double expected)
        => Assert.Equal(expected, StockView.Share(count, largest));

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("0", true)]
    [InlineData("0 kg", true)]
    [InlineData("0.0 kg", true)]
    [InlineData("2.5 kg", false)]
    [InlineData("0.5 kg", false)]
    [InlineData("10 L", false)]
    public void IsZero_ShouldReadTheNumberOfAMeasure(string? measure, bool expected)
        => Assert.Equal(expected, StockView.IsZero(measure));

    [Fact]
    public void Order_ShouldPutTheMostFirst_ThenByNameThenByIdentifier()
    {
        var bolts = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var nuts = Guid.Parse("00000000-0000-0000-0000-000000000002");
        var screws = Guid.Parse("00000000-0000-0000-0000-000000000003");
        var unnamedA = Guid.Parse("00000000-0000-0000-0000-000000000004");
        var unnamedB = Guid.Parse("00000000-0000-0000-0000-000000000005");

        var names = new Dictionary<Guid, string> { [bolts] = "bolts", [nuts] = "Nuts", [screws] = "Screws" };

        var ordered = StockView.Order(
            [
                new ContainerInventoryLine(screws, 4),
                new ContainerInventoryLine(unnamedB, 4),
                new ContainerInventoryLine(nuts, 9),
                new ContainerInventoryLine(unnamedA, 4),
                new ContainerInventoryLine(bolts, 4)
            ],
            guid => names.GetValueOrDefault(guid));

        Assert.Equal([nuts, unnamedA, unnamedB, bolts, screws], ordered.Select(l => l.ArticleGuid));
    }

    [Theory]
    [InlineData(StockView.BandNone, "Under 50% of the maximum")]
    [InlineData(StockView.BandHalf, "50% of the maximum or more")]
    [InlineData(StockView.BandHigh, "High: 80% of the maximum or more")]
    [InlineData(StockView.BandCritical, "Critical: 90% of the maximum or more")]
    [InlineData(StockView.BandReached, "Full: the maximum is reached")]
    [InlineData(StockView.BandExceeded, "Over capacity: above the maximum")]
    [InlineData(99, "Unknown level")]
    public void Band_Label_ShouldMapEveryBandAndFallBack(int band, string expected)
        => Assert.Equal(expected, ItemLabels.Band(Localizers.For<ItemText>(), band));
}
