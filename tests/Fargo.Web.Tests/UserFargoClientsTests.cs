using Fargo.Client.Authentication;
using Fargo.Client.Extensions;
using Fargo.Client.Factories;
using Fargo.Web.Authentication;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Text;

namespace Fargo.Web.Tests;

public class UserFargoClientsTests
{
    [Fact]
    public async Task EachSessionSendsItsOwnAccessToken()
    {
        var handler = new RecordingHandler();

        await using var provider = BuildProvider(handler);

        var sessions = provider.GetRequiredService<TokenSessionStore>();

        var farFuture = DateTimeOffset.UtcNow.AddHours(1);

        await sessions.SaveSessionAsync("session-a", new AuthTokens("token-a", "refresh-a", farFuture));
        await sessions.SaveSessionAsync("session-b", new AuthTokens("token-b", "refresh-b", farFuture));

        var clients = provider.GetRequiredService<UserFargoClients>();

        await clients.Create("session-a").V1.Articles.GetAsync();
        await clients.Create("session-b").V1.Articles.GetAsync();

        Assert.Equal(["Bearer token-a", "Bearer token-b"], handler.Authorizations);
    }

    [Fact]
    public async Task ASessionWithoutTokensSendsNoAuthorization()
    {
        var handler = new RecordingHandler();

        await using var provider = BuildProvider(handler);

        await provider.GetRequiredService<UserFargoClients>().Create("unknown").V1.Articles.GetAsync();

        Assert.Equal([null], handler.Authorizations);
    }

    [Fact]
    public async Task TheRequestGoesToTheConfiguredApiAddress()
    {
        var handler = new RecordingHandler();

        await using var provider = BuildProvider(handler);

        await provider.GetRequiredService<UserFargoClients>().Create("s").V1.Articles.GetAsync();

        Assert.Equal("api.test", handler.Hosts.Single());
    }

    private static ServiceProvider BuildProvider(RecordingHandler handler)
    {
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddDistributedMemoryCache();
        services.AddMemoryCache();
        services.AddFargo(new Uri("http://api.test"));
        services.AddSingleton<TokenSessionStore>();
        services.AddSingleton<UserFargoClients>();

        services.AddHttpClient<FargoClientFactory>().ConfigurePrimaryHttpMessageHandler(() => handler);

        return services.BuildServiceProvider();
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<string?> Authorizations { get; } = [];

        public List<string> Hosts { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Authorizations.Add(request.Headers.Authorization?.ToString());
            Hosts.Add(request.RequestUri!.Host);

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"items":[],"totalCount":0}""", Encoding.UTF8, "application/json")
            });
        }
    }
}
