using Fargo.Client.Extensions;
using Fargo.Client.Factories;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Text;

namespace Fargo.Client.Tests;

public sealed class AddFargoTests
{
    private sealed class RoutingHandler(List<Uri> requests) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            requests.Add(request.RequestUri!);

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json")
            });
        }
    }

    private static ServiceProvider Build(List<Uri> requests, out ClientConnectionContext context)
    {
        var services = new ServiceCollection();

        services.AddFargo(new Uri("https://api.test/base/"));
        services.AddHttpClient(nameof(FargoClientFactory))
            .ConfigurePrimaryHttpMessageHandler(() => new RoutingHandler(requests));

        var provider = services.BuildServiceProvider();
        context = provider.GetRequiredService<ClientConnectionContext>();

        return provider;
    }

    [Fact]
    public async Task ApiClient_SendsItsRequestsToTheConfiguredApiAddress()
    {
        var requests = new List<Uri>();
        await using var provider = Build(requests, out _);

        await provider.GetRequiredService<FargoApiClient>().V1.Articles.GetAsync();

        Assert.Equal(new Uri("https://api.test/base/v1/articles"), Assert.Single(requests));
    }

    [Fact]
    public async Task ApiClient_WhenTheApiAddressIsOverridden_UsesTheOverride()
    {
        var requests = new List<Uri>();
        await using var provider = Build(requests, out var context);

        context.ApiAddressOverride = new Uri("https://other.test/prefix/");

        await provider.GetRequiredService<FargoApiClient>().V1.Articles.GetAsync();

        Assert.Equal(new Uri("https://other.test/prefix/v1/articles"), Assert.Single(requests));
    }
}
