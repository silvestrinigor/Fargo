using Fargo.RealtimeHub.Contracts;

namespace Fargo.Client.Tests;

/// <summary>
/// The contracts are duplicated in the servers, so these literals pin the values both sides must share.
/// </summary>
public sealed class ContractTests
{
    [Fact]
    public void Hub_ShouldKeepTheWireNames()
    {
        Assert.Equal("/hubs/fargo", FargoRealtimeHub.Path);
        Assert.Equal("access_token", FargoRealtimeHub.AccessTokenQueryParameter);
        Assert.Equal("EntityChanged", FargoRealtimeHub.EntityChangedMethod);
    }

}
