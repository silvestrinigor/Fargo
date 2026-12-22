using Fargo.Client.Authentication;
using Fargo.Client.Extensions;
using Fargo.Client.Factories;
using Fargo.Web.Authentication;
using Fargo.Web.Common;
using Fargo.Web.Items;
using Fargo.Web.Partitions;
using Fargo.Web.ServiceAccounts;
using Fargo.Web.Users;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Security.Claims;
using System.Text;

namespace Fargo.Web.Tests;

/// <summary>
/// The read method on each entity's service queries its own events endpoint filtered by the entity and newest first,
/// and maps the DTOs to <see cref="HistoryEntry"/> keeping the order and <c>HasNextPage</c> the API returns. The
/// per-entity Article case is covered by <see cref="ArticleServiceHistoryTests"/>.
/// </summary>
public class EntityHistoryServiceTests
{
    private static readonly Guid Target = Guid.NewGuid();
    private static readonly Guid NewerEvent = Guid.NewGuid();
    private static readonly Guid OlderEvent = Guid.NewGuid();

    [Fact]
    public async Task PartitionService_QueriesPartitionEventsAndMapsNewestFirst()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        var page = await provider.GetRequiredService<PartitionService>().GetHistoryAsync(Target, page: 1, limit: 50);

        AssertEndpoint(handler, "/v1/partition-events", $"partitionGuid={Target}");
        AssertMapping(page);
    }

    [Fact]
    public async Task ItemService_QueriesItemEventsAndMapsNewestFirst()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        var page = await provider.GetRequiredService<ItemService>().GetHistoryAsync(Target, page: 1, limit: 50);

        AssertEndpoint(handler, "/v1/item-events", $"itemGuid={Target}");
        AssertMapping(page);
    }

    [Fact]
    public async Task ServiceAccountService_QueriesServiceAccountEventsAndMapsNewestFirst()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        var page = await provider.GetRequiredService<ServiceAccountService>().GetHistoryAsync(Target, page: 1, limit: 50);

        AssertEndpoint(handler, "/v1/service-account-events", $"serviceAccountGuid={Target}");
        AssertMapping(page);
    }

    [Fact]
    public async Task UserService_QueriesUserEventsAndMapsNewestFirst()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        var page = await provider.GetRequiredService<UserService>().GetUserHistoryAsync(Target, page: 1, limit: 50);

        AssertEndpoint(handler, "/v1/user-events", $"userGuid={Target}");
        AssertMapping(page);
    }

    [Fact]
    public async Task UserService_QueriesUserGroupEventsAndMapsNewestFirst()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        var page = await provider.GetRequiredService<UserService>().GetUserGroupHistoryAsync(Target, page: 1, limit: 50);

        AssertEndpoint(handler, "/v1/user-group-events", $"userGroupGuid={Target}");
        AssertMapping(page);
    }

    private static void AssertEndpoint(ApiHandler handler, string path, string entityFilter)
    {
        var request = Assert.Single(handler.Requests);
        Assert.Equal("GET", request.Method);
        Assert.StartsWith(path, request.Path);
        Assert.Contains(entityFilter, request.Query, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("sort=-occurredat", request.Query, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("page=1", request.Query, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("limit=50", request.Query, StringComparison.OrdinalIgnoreCase);
    }

    private static void AssertMapping(HistoryPage page)
    {
        Assert.True(page.HasNextPage);
        Assert.Equal([NewerEvent, OlderEvent], page.Entries.Select(e => e.Guid));
        Assert.Equal(2, page.Entries[0].EventType);
        Assert.Equal(1, page.Entries[1].EventType);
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
        services.AddSingleton<PartitionService>();
        services.AddSingleton<ItemService>();
        services.AddSingleton<ServiceAccountService>();
        services.AddSingleton<UserService>();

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

    private sealed record Recorded(string Method, string Path, string Query);

    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<Recorded> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(new Recorded(request.Method.Method, request.RequestUri!.AbsolutePath, request.RequestUri!.Query));

            var body = $$"""
                {
                    "items": [
                        { "guid": "{{NewerEvent}}", "eventType": 2, "occurredAt": "2024-02-01T10:00:00Z" },
                        { "guid": "{{OlderEvent}}", "eventType": 1, "occurredAt": "2024-01-01T10:00:00Z" }
                    ],
                    "hasNextPage": true
                }
                """;

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }
}
