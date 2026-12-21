using Fargo.Cli.Commands.Settings;

namespace Fargo.Cli.Tests.Commands;

public class SettingKeysTests
{
    [Theory]
    [InlineData("stock-event-retention", 3)]
    [InlineData("StockEventRetention", 3)]
    [InlineData("audit-log-retention", 2)]
    [InlineData("2", 2)]
    public void TryParse_AcceptsNamesAndNumbers(string value, int expected)
    {
        Assert.True(SettingKeys.TryParse(value, out var key, out _));
        Assert.Equal(expected, key);
    }

    [Fact]
    public void TryParse_RejectsAnUnknownKeyAndListsTheKnownOnes()
    {
        Assert.False(SettingKeys.TryParse("bogus", out _, out var error));
        Assert.Contains("stock-event-retention", error);
    }

    [Theory]
    [InlineData("container", 6)]
    [InlineData("user-group", 3)]
    [InlineData("service-account", 4)]
    [InlineData("5", 5)]
    public void TryParseScope_AcceptsEventTypes(string value, int expected)
    {
        Assert.True(SettingKeys.TryParseScope(value, out var scope, out _));
        Assert.Equal(expected, scope);
    }

    [Fact]
    public void TryParseScope_RejectsAnUnknownType()
        => Assert.False(SettingKeys.TryParseScope("nope", out _, out _));
}
