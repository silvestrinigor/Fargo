using Fargo.Core.Audits;
using Fargo.Infrastructure.Security;
using Microsoft.AspNetCore.Http;
using System.Net;

namespace Fargo.Infrastructure.Tests.Security;

public class HttpRequestContextTests
{
    private static HttpRequestContext For(HttpContext? httpContext)
        => new(new HttpContextAccessor { HttpContext = httpContext });

    [Fact]
    public void WhenThereIsNoHttpContext_ReportsASystemSourceWithoutAddress()
    {
        var context = For(null);

        Assert.Equal(AuditSourceType.System, context.SourceType);
        Assert.Null(context.IpAddress);
    }

    [Fact]
    public void ForARequest_ReportsApiAndTheRemoteAddress()
    {
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = IPAddress.Parse("192.168.1.100");

        var context = For(http);

        Assert.Equal(AuditSourceType.Api, context.SourceType);
        Assert.Equal(IPAddress.Parse("192.168.1.100"), context.IpAddress);
    }

    [Fact]
    public void WhenTheAddressIsAnIPv4MappedIPv6_ReportsTheIPv4Address()
    {
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = IPAddress.Parse("192.168.1.100").MapToIPv6();

        Assert.Equal(IPAddress.Parse("192.168.1.100"), For(http).IpAddress);
    }

    [Fact]
    public void TheForwardedForHeaderIsNeverReadDirectly()
    {
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.1");
        http.Request.Headers["X-Forwarded-For"] = "6.6.6.6";

        Assert.Equal(IPAddress.Parse("10.0.0.1"), For(http).IpAddress);
    }
}
