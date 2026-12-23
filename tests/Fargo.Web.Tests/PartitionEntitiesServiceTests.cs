using Fargo.Client.Authentication;
using Fargo.Client.Extensions;
using Fargo.Client.Factories;
using Fargo.Web.Authentication;
using Fargo.Web.Common;
using Fargo.Web.Partitions;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Web;

namespace Fargo.Web.Tests;

public class PartitionEntitiesServiceTests
{
    private static readonly Guid PartitionGuid = Guid.NewGuid();
    private static readonly Guid ArticleGuid = Guid.NewGuid();
    private static readonly Guid ItemGuid = Guid.NewGuid();
    private static readonly Guid UserGuid = Guid.NewGuid();
    private static readonly Guid ServiceAccountGuid = Guid.NewGuid();

    [Fact]
    public async Task ShouldReadThePartitionEntitiesWithTheSearchAndPage()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        await provider.GetRequiredService<PartitionEntitiesService>().ListAsync([PartitionGuid], null, " bolt ", 2, 50);

        var request = Assert.Single(handler.Requests, r => r.AbsolutePath == "/v1/entities");
        var query = HttpUtility.ParseQueryString(request.Query);
        Assert.Equal(PartitionGuid.ToString(), query["partitionGuids"]);
        Assert.Equal("bolt", query["search"]);
        Assert.Equal("2", query["page"]);
        Assert.Equal("50", query["limit"]);
    }

    [Fact]
    public async Task ShouldSendEveryRequestedTypeAndPartition()
    {
        var other = Guid.NewGuid();
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        await provider.GetRequiredService<PartitionEntitiesService>().ListAsync([PartitionGuid, other], [0, 1], null, 1, 50);

        var request = Assert.Single(handler.Requests, r => r.AbsolutePath == "/v1/entities");
        var query = HttpUtility.ParseQueryString(request.Query);

        var partitions = query.GetValues("partitionGuids");
        Assert.NotNull(partitions);
        Assert.Equal([PartitionGuid.ToString(), other.ToString()], partitions);

        var types = query.GetValues("types");
        Assert.NotNull(types);
        Assert.Equal(["0", "1"], types);
    }

    [Fact]
    public async Task ShouldOmitThePartitionAndTypeFiltersWhenNoneAreGiven()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        await provider.GetRequiredService<PartitionEntitiesService>().ListAsync(null, null, null, 1, 50);

        var request = Assert.Single(handler.Requests, r => r.AbsolutePath == "/v1/entities");
        var query = HttpUtility.ParseQueryString(request.Query);
        Assert.Null(query["partitionGuids"]);
        Assert.Null(query["types"]);
    }

    [Theory]
    [InlineData("/v1/items")]
    [InlineData("/v1/users")]
    [InlineData("/v1/service-accounts")]
    public async Task ShouldReadTheDetailsOfEachKindFilteredByGuid(string path)
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        await provider.GetRequiredService<PartitionEntitiesService>().ListAsync([PartitionGuid], null, null, 1, 50);

        var request = Assert.Single(handler.Requests, r => r.AbsolutePath == path);
        var guids = HttpUtility.ParseQueryString(request.Query).GetValues("guids");
        Assert.NotNull(guids);
        Assert.Equal(path == "/v1/items" ? 1 : 2, guids.Length);
    }

    [Fact]
    public async Task ShouldNotReadAKindThatHasNoEntityInThePage()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        await provider.GetRequiredService<PartitionEntitiesService>().ListAsync([PartitionGuid], null, null, 1, 50);

        Assert.DoesNotContain(handler.Requests, r => r.AbsolutePath is "/v1/user-groups" or "/v1/supply-orders");
    }

    [Fact]
    public async Task ShouldKeepTheOrderOfTheEntitiesAndShowTheirDetails()
    {
        await using var provider = await BuildAsync(new ApiHandler());

        var page = await provider.GetRequiredService<PartitionEntitiesService>().ListAsync([PartitionGuid], null, null, 1, 50);

        Assert.Equal([ItemGuid, UserGuid, ServiceAccountGuid], page.Rows.Select(r => r.Guid));
        Assert.Equal(7, page.TotalCount);
        Assert.True(page.HasNextPage);

        var item = page.Rows[0];
        Assert.Equal(PartitionEntityKind.Item, item.Kind);
        Assert.Equal("Bolt", item.Title);
        Assert.Equal(ReferenceState.Available, item.TitleState);
        Assert.Equal(2, item.ItemStatus);

        var user = page.Rows[1];
        Assert.Equal(PartitionEntityKind.User, user.Kind);
        Assert.Equal("alice", user.Title);
        Assert.Equal("Alice Smith", user.Detail);
        Assert.True(user.Inactive);
        Assert.False(user.Admin);
    }

    [Fact]
    public async Task ShouldMarkAnActorWithoutDetailsAsRestricted()
    {
        await using var provider = await BuildAsync(new ApiHandler());

        var page = await provider.GetRequiredService<PartitionEntitiesService>().ListAsync([PartitionGuid], null, null, 1, 50);

        var row = page.Rows[2];
        Assert.Equal(PartitionEntityKind.User, row.Kind);
        Assert.Equal(ReferenceState.Restricted, row.TitleState);
        Assert.Null(row.Title);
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
        services.AddSingleton<PartitionEntitiesService>();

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

    private sealed record Recorded(string AbsolutePath, string Query);

    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<Recorded> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!;

            Requests.Add(new Recorded(uri.AbsolutePath, uri.Query));

            var json = uri.AbsolutePath switch
            {
                var path when path == "/v1/entities" => $$"""{"items":[{"guid":"{{ItemGuid}}","entityType":1},{"guid":"{{UserGuid}}","entityType":2},{"guid":"{{ServiceAccountGuid}}","entityType":2}],"totalCount":7,"hasNextPage":true}""",
                "/v1/identity/access" => $$"""{"permissions":[208,408],"partitions":[]}""",
                "/v1/items" => $$"""{"items":[{"guid":"{{ItemGuid}}","articleGuid":"{{ArticleGuid}}","status":2,"isFixed":false}],"totalCount":1,"hasNextPage":false}""",
                "/v1/users" => $$"""{"items":[{"guid":"{{UserGuid}}","nameid":"alice","firstName":"Alice","lastName":"Smith","isActive":false,"isAdmin":false}],"totalCount":1,"hasNextPage":false}""",
                "/v1/entities/by-guids" => $$"""{"items":[{"guid":"{{ArticleGuid}}","entityType":0,"name":"Bolt"}],"totalCount":1,"hasNextPage":false}""",
                _ => """{"items":[],"totalCount":0,"hasNextPage":false}"""
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        }
    }
}
