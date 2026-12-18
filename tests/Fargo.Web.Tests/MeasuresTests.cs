using Fargo.Web.Articles;

namespace Fargo.Web.Tests;

public class MeasuresTests
{
    [Theory]
    [InlineData("2.5 kg")]
    [InlineData("8g")]
    [InlineData("10 LB")]
    [InlineData("1 t")]
    [InlineData("")]
    [InlineData(null)]
    public void Mass_ShouldAcceptWhatTheApiAccepts(string? value)
        => Assert.True(Measures.IsValid(MeasureKind.Mass, value));

    [Theory]
    [InlineData("2,5 kg")]
    [InlineData("kg")]
    [InlineData("5")]
    [InlineData("5 cm")]
    [InlineData("5  kg")]
    public void Mass_ShouldRejectOtherText(string value)
        => Assert.False(Measures.IsValid(MeasureKind.Mass, value));

    [Theory]
    [InlineData("10 cm")]
    [InlineData("3mm")]
    [InlineData("1.5 M")]
    [InlineData("12 in")]
    public void Length_ShouldAcceptWhatTheApiAccepts(string value)
        => Assert.True(Measures.IsValid(MeasureKind.Length, value));

    [Theory]
    [InlineData("10 kg")]
    [InlineData("cm 10")]
    public void Length_ShouldRejectOtherText(string value)
        => Assert.False(Measures.IsValid(MeasureKind.Length, value));

    [Theory]
    [InlineData("730.00:00:00", 730)]
    [InlineData("1.00:00:00", 1)]
    [InlineData("bad", null)]
    [InlineData(null, null)]
    public void ShelfLifeDays_ShouldReadTheApiFormat(string? value, int? expected)
        => Assert.Equal(expected, Measures.ShelfLifeDays(value));

    [Theory]
    [InlineData("1.5 m3", true)]
    [InlineData("200cm3", true)]
    [InlineData("3 FT3", true)]
    [InlineData("1.5 m", false)]
    [InlineData("2 kg", false)]
    public void Volume_ShouldAcceptOnlyVolumeUnits(string value, bool valid)
        => Assert.Equal(valid, Measures.IsValid(MeasureKind.Volume, value));
}
