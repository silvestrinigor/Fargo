using Fargo.Cli.Configurations;

namespace Fargo.Cli.Tests.Realtime;

public sealed class RealtimeAddressResolverTests
{
    [Fact]
    public void Resolve_OptionWins()
    {
        var result = RealtimeAddressResolver.Resolve(new Uri("https://a/"), new Uri("https://b/"));

        Assert.Equal(new Uri("https://a/"), result.Url);
        Assert.Equal(RealtimeAddressSource.Option, result.Source);
    }

    [Fact]
    public void Resolve_UsesTheConfiguredAddress_WithoutTheOption()
    {
        var result = RealtimeAddressResolver.Resolve(null, new Uri("https://b/"));

        Assert.Equal(new Uri("https://b/"), result.Url);
        Assert.Equal(RealtimeAddressSource.Config, result.Source);
    }

    [Fact]
    public void Resolve_WithoutOptionOrConfig_ReportsHowToSetOne()
    {
        var result = RealtimeAddressResolver.Resolve(null, null);

        Assert.Null(result.Url);
        Assert.Contains("--realtime-server", result.Error);
        Assert.Contains("set-realtime-server", result.Error);
    }
}
