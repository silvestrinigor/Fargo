using Fargo.Core.Informations;

namespace Fargo.Core.Tests.Informations;

public class UnitValueScoreTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    public void Constructor_WhenInRange_ShouldKeepTheValue(int value)
        => Assert.Equal(value, new UnitValueScore(value).Value);

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    [InlineData(-1)]
    public void Constructor_WhenOutOfRange_ShouldThrow(int value)
        => Assert.Throws<ArgumentOutOfRangeException>(() => new UnitValueScore(value));

    [Fact]
    public void Equality_ShouldCompareByValue()
        => Assert.Equal(new UnitValueScore(4), new UnitValueScore(4));
}
