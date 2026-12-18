using Fargo.Client.Authentication;
using Fargo.Client.Extensions;
using Fargo.Client.Factories;
using Fargo.Web.Authentication;
using Fargo.Web.Common;
using Fargo.Web.Items;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Security.Claims;
using System.Text;

namespace Fargo.Web.Tests;

public class ItemServiceUsageTests
{
    private static readonly Guid ContainerGuid = Guid.NewGuid();

    [Fact]
    public async Task GetUsageAsync_ShouldReadTheUsageOfTheContainerIncludingWhatIsLost()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        var usage = await provider.GetRequiredService<ItemService>().GetUsageAsync(ContainerGuid);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("GET", request.Method);
        Assert.Equal($"/v1/items/{ContainerGuid}/usage", request.Path, ignoreCase: true);

        Assert.NotNull(usage);
        Assert.Equal("2.5 kg", usage.MassUsed);
        Assert.Equal("10 kg", usage.MassMaximum);
        Assert.Equal(25, usage.MassPercent);
        Assert.Equal("1.5 kg", usage.MassLost);
        Assert.Equal("30 L", usage.VolumeUsed);
        Assert.Null(usage.VolumeMaximum);
        Assert.Null(usage.VolumePercent);
        Assert.Equal("4 L", usage.VolumeLost);
        Assert.True(usage.HasItemsWithoutMass);
        Assert.False(usage.HasItemsWithoutVolume);
    }

    private static async Task<ServiceProvider> BuildAsync(ApiHandler handler)
    {
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddDistributedMemoryCache();
        services.AddMemoryCache();
        services.AddFargo(new Uri("http://api.test"));
        services.AddHttpClient<FargoClientFactory>().ConfigurePrimaryHttpMessageHandler(() => handler);
        services.AddSingleton<TokenSessionStore>();
        services.AddSingleton<UserFargoClients>();
        services.AddSingleton<AuthenticationStateProvider, SignedIn>();
        services.AddSingleton<CurrentUserApi>();
        services.AddSingleton<UserAccessService>();
        services.AddSingleton<NameResolver>();
        services.AddSingleton<ItemService>();

        var provider = services.BuildServiceProvider();

        await provider.GetRequiredService<TokenSessionStore>().SaveSessionAsync(
            SignedIn.SessionId, new AuthTokens("token", "refresh", DateTimeOffset.UtcNow.AddHours(1)));

        return provider;
    }

    private sealed class SignedIn : AuthenticationStateProvider
    {
        public const string SessionId = "session";

        public override Task<AuthenticationState> GetAuthenticationStateAsync()
            => Task.FromResult(new AuthenticationState(new ClaimsPrincipal(
                new ClaimsIdentity([new Claim(AuthConstants.SessionIdClaim, SessionId)], "test"))));
    }

    private sealed record Recorded(string Method, string Path);

    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<Recorded> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(new Recorded(request.Method.Method, request.RequestUri!.AbsolutePath));

            var body = $$"""
                {
                    "containerGuid": "{{ContainerGuid}}",
                    "mass": { "used": "2.5 kg", "maximum": "10 kg", "utilizationPercentage": 25, "lost": "1.5 kg" },
                    "volume": { "used": "30 L", "lost": "4 L" },
                    "containsItemsWithoutMass": true,
                    "containsItemsWithoutVolume": false
                }
                """;

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }
}
