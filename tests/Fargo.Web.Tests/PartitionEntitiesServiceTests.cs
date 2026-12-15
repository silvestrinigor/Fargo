using System.Net;
using System.Security.Claims;
using System.Text;
using System.Web;
using Fargo.Client.Authentication;
using Fargo.Client.Extensions;
using Fargo.Client.Factories;
using Fargo.Web.Authentication;
using Fargo.Web.Common;
using Fargo.Web.Partitions;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.Web.Tests;

public class PartitionEntitiesServiceTests
{
    private static readonly Guid PartitionGuid = Guid.NewGuid();
    private static readonly Guid ArticleGuid = Guid.NewGuid();

    [Theory]
    [InlineData(PartitionEntityKind.Article, "/v1/articles")]
    [InlineData(PartitionEntityKind.Item, "/v1/items")]
    [InlineData(PartitionEntityKind.User, "/v1/users")]
    [InlineData(PartitionEntityKind.UserGroup, "/v1/user-groups")]
    public async Task ShouldFilterByThePartitionAndPassTheSearchAndPage(PartitionEntityKind kind, string path)
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        await provider.GetRequiredService<PartitionEntitiesService>().ListAsync(kind, PartitionGuid, " bolt ", 2, 50);

        var request = Assert.Single(handler.Requests, r => r.AbsolutePath == path);
        var query = HttpUtility.ParseQueryString(request.Query);
        Assert.Equal(PartitionGuid.ToString(), query["childOfAnyOfThesePartitions"]);
        Assert.Equal("bolt", query["search"]);
        Assert.Equal("2", query["page"]);
        Assert.Equal("50", query["limit"]);
    }

    [Fact]
    public async Task Items_ShouldShowTheNameOfTheirArticle()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        var page = await provider.GetRequiredService<PartitionEntitiesService>()
            .ListAsync(PartitionEntityKind.Item, PartitionGuid, null, 1, 50);

        var row = Assert.Single(page.Rows);
        Assert.Equal("Bolt", row.Title);
        Assert.Equal(ReferenceState.Available, row.TitleState);
        Assert.Equal(2, row.ItemStatus);
        Assert.Equal(7, page.TotalCount);
        Assert.True(page.HasNextPage);
    }

    [Fact]
    public async Task Users_ShouldShowTheUsernameWithTheFullNameAndFlags()
    {
        await using var provider = await BuildAsync(new ApiHandler());

        var page = await provider.GetRequiredService<PartitionEntitiesService>()
            .ListAsync(PartitionEntityKind.User, PartitionGuid, null, 1, 50);

        var row = Assert.Single(page.Rows);
        Assert.Equal("alice", row.Title);
        Assert.Equal("Alice Smith", row.Detail);
        Assert.True(row.Inactive);
        Assert.False(row.Admin);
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
                "/v1/items" => $$"""{"items":[{"guid":"{{Guid.NewGuid()}}","articleGuid":"{{ArticleGuid}}","status":2,"isFixed":false}],"totalCount":7,"hasNextPage":true}""",
                "/v1/users" => $$"""{"items":[{"guid":"{{Guid.NewGuid()}}","nameid":"alice","firstName":"Alice","lastName":"Smith","isActive":false,"isAdmin":false}],"totalCount":1,"hasNextPage":false}""",
                var path when path == $"/v1/articles/{ArticleGuid}" => $$"""{"guid":"{{ArticleGuid}}","name":"Bolt"}""",
                _ => """{"items":[],"totalCount":0,"hasNextPage":false}"""
            };

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        }
    }
}
