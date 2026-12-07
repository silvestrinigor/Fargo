using Fargo.Cli.Configurations;
using Fargo.Client.Discovery;
using System.Net;
using System.Text;

namespace Fargo.Cli.Tests.Realtime;

public sealed class RealtimeAddressResolverTests
{
    private static readonly Uri Server = new("https://api.example.com/");

    private const string WithRealtime =
        """{"services":{"api":{"url":"https://api.example.com/"},"realtime":{"url":"https://rt.example.com/","hubPath":"/hubs/fargo","status":"up"}}}""";

    private const string WithoutRealtime =
        """{"services":{"api":{"url":"https://api.example.com/"},"realtime":null}}""";

    private static RealtimeAddressResolver Create(Func<HttpRequestMessage, HttpResponseMessage> respond, out List<Uri> requests)
    {
        var seen = new List<Uri>();
        requests = seen;
        return new RealtimeAddressResolver(new FargoDiscoveryClient(new HttpClient(new StubHandler(request =>
        {
            seen.Add(request.RequestUri!);
            return respond(request);
        }))));
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK)
        => new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Resolve_OptionWins_WithoutDiscovery()
    {
        var resolver = Create(_ => Json(WithRealtime), out var requests);

        var result = await resolver.ResolveAsync(new Uri("https://a/"), new Uri("https://b/"), Server, default);

        Assert.Equal(new Uri("https://a/"), result.Url);
        Assert.Equal(RealtimeAddressSource.Option, result.Source);
        Assert.Empty(requests);
    }

    [Fact]
    public async Task Resolve_ConfigBeatsDiscovery()
    {
        var resolver = Create(_ => Json(WithRealtime), out var requests);

        var result = await resolver.ResolveAsync(null, new Uri("https://b/"), Server, default);

        Assert.Equal(new Uri("https://b/"), result.Url);
        Assert.Equal(RealtimeAddressSource.Config, result.Source);
        Assert.Empty(requests);
    }

    [Fact]
    public async Task Resolve_UsesDiscoveryOfTheActiveServer()
    {
        var resolver = Create(_ => Json(WithRealtime), out var requests);

        var result = await resolver.ResolveAsync(null, null, Server, default);

        Assert.Equal(new Uri("https://rt.example.com/"), result.Url);
        Assert.Equal(RealtimeAddressSource.Discovery, result.Source);
        Assert.Equal("up", result.Status);
        Assert.Equal(new Uri("https://api.example.com/.well-known/fargo"), Assert.Single(requests));
    }

    [Fact]
    public async Task Resolve_ServerWithoutRealtime_ReportsIt()
    {
        var resolver = Create(_ => Json(WithoutRealtime), out _);

        var result = await resolver.ResolveAsync(null, null, Server, default);

        Assert.Null(result.Url);
        Assert.Contains("has no real-time service", result.Error);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "")]
    [InlineData(HttpStatusCode.OK, "<html>not json</html>")]
    public async Task Resolve_OlderServer_ReportsNoDiscovery(HttpStatusCode status, string body)
    {
        var resolver = Create(_ => Json(body, status), out _);

        var result = await resolver.ResolveAsync(null, null, Server, default);

        Assert.Null(result.Url);
        Assert.Contains("does not support discovery", result.Error);
    }

    [Fact]
    public async Task Resolve_UnreachableServer_ReportsFailure()
    {
        var resolver = Create(_ => throw new HttpRequestException("refused"), out _);

        var result = await resolver.ResolveAsync(null, null, Server, default);

        Assert.Null(result.Url);
        Assert.Contains("Could not reach", result.Error);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(respond(request));
    }
}
