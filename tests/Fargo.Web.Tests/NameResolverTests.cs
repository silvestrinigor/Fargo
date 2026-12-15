using System.Net;
using System.Security.Claims;
using System.Text;
using Fargo.Client.Authentication;
using Fargo.Client.Extensions;
using Fargo.Client.Factories;
using Fargo.Web.Authentication;
using Fargo.Web.Common;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.Web.Tests;

public class NameResolverTests
{
    private static readonly Guid Known = Guid.NewGuid();
    private static readonly Guid Forbidden = Guid.NewGuid();

    [Fact]
    public async Task ShouldReturnTheNamesItCanReadAndLeaveOutTheOthers()
    {
        var handler = new PartitionHandler();

        await using var provider = await BuildAsync(handler);

        var names = await provider.GetRequiredService<NameResolver>().PartitionsAsync([Known, Forbidden]);

        Assert.Equal("Warehouse A", names[Known]);
        Assert.False(names.ContainsKey(Forbidden));
    }

    [Fact]
    public async Task ShouldReadEachNameOnlyOncePerScope()
    {
        var handler = new PartitionHandler();

        await using var provider = await BuildAsync(handler);

        var resolver = provider.GetRequiredService<NameResolver>();

        await resolver.PartitionsAsync([Known]);
        await resolver.PartitionsAsync([Known, Known]);

        Assert.Equal(1, handler.Calls(Known));
    }

    [Fact]
    public async Task ShouldNotCacheAFailure()
    {
        var handler = new PartitionHandler();

        await using var provider = await BuildAsync(handler);

        var resolver = provider.GetRequiredService<NameResolver>();

        await resolver.PartitionsAsync([Forbidden]);
        await resolver.PartitionsAsync([Forbidden]);

        Assert.Equal(2, handler.Calls(Forbidden));
    }

    private static async Task<ServiceProvider> BuildAsync(PartitionHandler handler)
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
        services.AddSingleton<NameResolver>();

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

    private sealed class PartitionHandler : HttpMessageHandler
    {
        private readonly List<string> paths = [];

        public int Calls(Guid guid) => paths.Count(p => p.EndsWith(guid.ToString(), StringComparison.OrdinalIgnoreCase));

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;

            lock (paths)
            {
                paths.Add(path);
            }

            if (path.EndsWith(Known.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($$"""{"guid":"{{Known}}","name":"Warehouse A"}""", Encoding.UTF8, "application/json")
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden)
            {
                Content = new StringContent("""{"title":"Forbidden","status":403}""", Encoding.UTF8, "application/problem+json")
            });
        }
    }
}