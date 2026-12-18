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
    private static readonly Guid Broken = Guid.NewGuid();
    private static readonly Guid OutsideAccess = Guid.NewGuid();

    [Fact]
    public async Task Partitions_ShouldTellAvailableRestrictedAndUnavailableApart()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler, readPartitions: true);

        var names = await provider.GetRequiredService<NameResolver>().PartitionsAsync([Known, Hidden, Broken, OutsideAccess]);

        Assert.Equal(ResolvedName.Available("Warehouse A"), names[Known]);
        Assert.Equal(ReferenceState.Restricted, names[Hidden].State);
        Assert.Equal(ReferenceState.Unavailable, names[Broken].State);
        Assert.Equal(ReferenceState.Restricted, names[OutsideAccess].State);
    }

    [Fact]
    public async Task APartitionOutsideTheUsersAccess_ShouldBeRestrictedWithoutARequest()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler, readPartitions: true);

        await provider.GetRequiredService<NameResolver>().PartitionsAsync([OutsideAccess]);

        Assert.Equal(0, handler.Calls(OutsideAccess));
    }

    [Fact]
    public async Task WithoutReadPartition_EveryPartitionShouldBeHiddenWithoutARequest()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler, readPartitions: false);

        var names = await provider.GetRequiredService<NameResolver>().PartitionsAsync([Known, Hidden]);

        Assert.All(names.Values, n => Assert.Equal(ReferenceState.NoPermission, n.State));
        Assert.Equal(0, handler.Calls(Known));
    }

    [Fact]
    public async Task AvailableAndRestrictedOutcomes_ShouldBeCachedButFailuresNot()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler, readPartitions: true);
        var resolver = provider.GetRequiredService<NameResolver>();

        await resolver.PartitionsAsync([Known, Hidden, Broken]);
        await resolver.PartitionsAsync([Known, Hidden, Broken]);

        Assert.Equal(1, handler.Calls(Known));
        Assert.Equal(1, handler.Calls(Hidden));
        Assert.Equal(2, handler.Calls(Broken));
    }

    [Fact]
    public async Task AnArticleTheUserCannotSee_ShouldBeRestricted()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler, readPartitions: true);

        var names = await provider.GetRequiredService<NameResolver>().ArticlesAsync([Hidden]);

        Assert.Equal(ReferenceState.Restricted, names[Hidden].State);
    }

    private static async Task<ServiceProvider> BuildAsync(ApiHandler handler, bool readPartitions)
    {
        handler.ReadPartitions = readPartitions;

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

    // Known can be read, Hidden is out of reach (404), Broken fails (500). OutsideAccess is not in the user's access.
    private sealed class ApiHandler : HttpMessageHandler
    {
        private readonly List<string> paths = [];

        public bool ReadPartitions { get; set; }

        public int Calls(Guid guid)
        {
            lock (paths)
            {
                return paths.Count(p => p.EndsWith(guid.ToString(), StringComparison.OrdinalIgnoreCase));
            }
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;

            lock (paths)
            {
                paths.Add(path);
            }

            if (path.EndsWith("/identity/access", StringComparison.OrdinalIgnoreCase))
            {
                var permissions = ReadPartitions ? $"[{FargoPermissions.ReadPartition}]" : "[]";

                return Json(HttpStatusCode.OK,
                    $$"""{"permissions":{{permissions}},"partitions":["{{Known}}","{{Hidden}}","{{Broken}}"]}""");
            }

            if (path.EndsWith(Known.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                return Json(HttpStatusCode.OK, $$"""{"guid":"{{Known}}","name":"Warehouse A"}""");
            }

            if (path.EndsWith(Broken.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                return Json(HttpStatusCode.InternalServerError, """{"title":"Boom","status":500}""", "application/problem+json");
            }

            return Json(HttpStatusCode.NotFound, """{"title":"Not found","status":404}""", "application/problem+json");
        }

        private static Task<HttpResponseMessage> Json(HttpStatusCode status, string body, string type = "application/json")
            => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, type) });
    }
}
