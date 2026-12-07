using Fargo.Client.Discovery;
using Fargo.Realtime.Contracts;
using System.Net;
using System.Text;

namespace Fargo.Client.Tests;

public sealed class FargoDiscoveryClientTests
{
    private static FargoDiscoveryClient Create(HttpStatusCode status, string body, List<Uri>? requests = null)
        => new(new HttpClient(new Handler(request =>
        {
            requests?.Add(request.RequestUri!);
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        })));

    [Fact]
    public async Task GetAsync_ParsesTheDocument()
    {
        var requests = new List<Uri>();
        var client = Create(HttpStatusCode.OK,
            """{"services":{"api":{"url":"https://api/"},"realtime":{"url":"https://rt/","hubPath":"/hubs/fargo","status":"up"}}}""",
            requests);

        var document = await client.GetAsync(new Uri("https://host/base"));

        Assert.Equal(new Uri("https://api/"), document.Services.Api.Url);
        Assert.Equal(new Uri("https://rt/"), document.Services.Realtime!.Url);
        Assert.Equal("/hubs/fargo", document.Services.Realtime.HubPath);
        Assert.Equal(FargoDiscovery.Statuses.Up, document.Services.Realtime.Status);
        Assert.Equal(new Uri("https://host/base/.well-known/fargo"), Assert.Single(requests));
    }

    [Fact]
    public async Task GetAsync_MissingRealtime_IsNull()
    {
        var client = Create(HttpStatusCode.OK, """{"services":{"api":{"url":"https://api/"}}}""");

        var document = await client.GetAsync(new Uri("https://host/"));

        Assert.Null(document.Services.Realtime);
    }

    [Fact]
    public async Task GetAsync_UnknownStatus_IsKeptAsReceived()
    {
        var client = Create(HttpStatusCode.OK,
            """{"services":{"api":{"url":"https://api/"},"realtime":{"url":"https://rt/","hubPath":"/h","status":"degraded"}}}""");

        var document = await client.GetAsync(new Uri("https://host/"));

        Assert.Equal("degraded", document.Services.Realtime!.Status);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "")]
    [InlineData(HttpStatusCode.OK, "<html>hello</html>")]
    [InlineData(HttpStatusCode.OK, "{}")]
    public async Task GetAsync_NotADiscoveryDocument_Throws(HttpStatusCode status, string body)
    {
        var client = Create(status, body);

        await Assert.ThrowsAsync<FargoDiscoveryNotSupportedException>(() => client.GetAsync(new Uri("https://host/")));
    }

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(respond(request));
    }
}
