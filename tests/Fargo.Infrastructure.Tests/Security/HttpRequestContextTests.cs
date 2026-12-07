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
        Assert.False(context.IsLlmRequest);
    }

    [Fact]
    public void ForARequest_ReportsHttpAndTheRemoteAddress()
    {
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = IPAddress.Parse("192.168.1.100");

        var context = For(http);

        Assert.Equal(AuditSourceType.Http, context.SourceType);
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

    [Theory]
    [InlineData("llm", true)]
    [InlineData("LLM", true)]
    [InlineData(" llm ", true)]
    [InlineData("browser", false)]
    [InlineData("", false)]
    public void IsLlmRequest_ReadsTheClientKindHeader(string value, bool expected)
    {
        var http = new DefaultHttpContext();
        http.Request.Headers["X-Fargo-Client-Kind"] = value;

        Assert.Equal(expected, For(http).IsLlmRequest);
    }

    [Fact]
    public void IsLlmRequest_IsFalseWithoutTheHeader()
        => Assert.False(For(new DefaultHttpContext()).IsLlmRequest);
}
