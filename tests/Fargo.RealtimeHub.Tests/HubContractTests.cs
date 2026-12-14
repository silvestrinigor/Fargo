using Fargo.RealtimeHub.Contracts;

namespace Fargo.RealtimeHub.Tests;

/// <summary>
/// The hub contract is duplicated in the real-time service and in Fargo.Client, so these literals pin the values
/// both sides must share.
/// </summary>
public sealed class HubContractTests
{
    [Fact]
    public void Hub_ShouldKeepTheWireNames()
    {
        Assert.Equal("/hubs/fargo", FargoRealtimeHub.Path);
        Assert.Equal("access_token", FargoRealtimeHub.AccessTokenQueryParameter);
        Assert.Equal("EntityChanged", FargoRealtimeHub.EntityChangedMethod);
    }
}
