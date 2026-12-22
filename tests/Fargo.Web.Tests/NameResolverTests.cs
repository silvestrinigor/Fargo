using Fargo.Client.Authentication;
using Fargo.Client.Extensions;
using Fargo.Client.Factories;
using Fargo.Web.Authentication;
using Fargo.Web.Common;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Security.Claims;
using System.Text;

namespace Fargo.Web.Tests;

public class NameResolverTests
{
    private static readonly Guid Known = Guid.NewGuid();
    private static readonly Guid Hidden = Guid.NewGuid();

    [Fact]
    public async Task Resolve_ReturnsTheNameOfWhatCameBackAndRestrictsTheRest()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        var names = await provider.GetRequiredService<NameResolver>().PartitionsAsync([Known, Hidden]);

        Assert.Equal(ResolvedName.Available("Warehouse A"), names[Known]);
        Assert.Equal(ReferenceState.Restricted, names[Hidden].State);
    }

    [Fact]
    public async Task ResolvedOutcomes_AreCached_AvailableAndRestrictedAlike()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);
        var resolver = provider.GetRequiredService<NameResolver>();

        await resolver.PartitionsAsync([Known, Hidden]);
        await resolver.PartitionsAsync([Known, Hidden]);

        // Both outcomes are cached after the first request, so the second resolve reads nothing.
        Assert.Equal(1, handler.ResolveCalls);
    }

    [Fact]
    public async Task AFailedRequest_IsNotCached_SoTheNextViewTriesAgain()
    {
        var handler = new ApiHandler { Fail = true };
        await using var provider = await BuildAsync(handler);
        var resolver = provider.GetRequiredService<NameResolver>();

        var first = await resolver.PartitionsAsync([Known]);
        var second = await resolver.PartitionsAsync([Known]);

        Assert.Equal(ReferenceState.Restricted, first[Known].State);
        Assert.Equal(ReferenceState.Restricted, second[Known].State);
        Assert.Equal(2, handler.ResolveCalls);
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

    // Resolves through GET /entities/by-guids: Known comes back with a name, everything else is left out.
    // With Fail set, the request errors so the resolver treats the batch as restricted without caching it.
    private sealed class ApiHandler : HttpMessageHandler
    {
        private int resolveCalls;

        public bool Fail { get; init; }

        public int ResolveCalls => resolveCalls;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (!request.RequestUri!.AbsolutePath.EndsWith("/entities/by-guids", StringComparison.OrdinalIgnoreCase))
            {
                return Json(HttpStatusCode.NotFound, """{"title":"Not found","status":404}""", "application/problem+json");
            }

            Interlocked.Increment(ref resolveCalls);

            if (Fail)
            {
                return Json(HttpStatusCode.InternalServerError, """{"title":"Boom","status":500}""", "application/problem+json");
            }

            return Json(HttpStatusCode.OK,
                $$"""
                {"items":[{"guid":"{{Known}}","entityType":4,"name":"Warehouse A","description":"","partitionGuids":[]}],
                "totalCount":1,"page":1,"limit":100,"hasNextPage":false,"hasPreviousPage":false,"totalPages":1}
                """);
        }

        private static Task<HttpResponseMessage> Json(HttpStatusCode status, string body, string type = "application/json")
            => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, type) });
    }
}
