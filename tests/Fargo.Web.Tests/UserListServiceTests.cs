using Fargo.Client.Authentication;
using Fargo.Client.Extensions;
using Fargo.Client.Factories;
using Fargo.Web.Authentication;
using Fargo.Web.Common;
using Fargo.Web.Partitions;
using Fargo.Web.Users;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Security.Claims;
using System.Text;

namespace Fargo.Web.Tests;

/// <summary>
/// The paged, filtered list methods the lazy Users tree is built on send the right filter to the right endpoint and
/// map the DTOs to list items keeping the API's order, total and <c>HasNextPage</c>.
/// </summary>
public class UserListServiceTests
{
    private static readonly Guid GroupGuid = Guid.NewGuid();
    private static readonly Guid FirstGuid = Guid.NewGuid();
    private static readonly Guid SecondGuid = Guid.NewGuid();

    [Fact]
    public async Task Users_MembersOfAGroup_FilterByUserGroupGuids()
    {
        var handler = new ApiHandler(UsersBody);
        await using var provider = await BuildAsync(handler);

        var result = await provider.GetRequiredService<UserService>()
            .GetUsersPageAsync(new UserQuery(UserGroupGuids: [GroupGuid]), page: 1, limit: 50);

        AssertEndpoint(handler, "/v1/users", $"userGroupGuids={GroupGuid}");
        AssertPage(result.Items.Select(u => u.Guid), result.TotalCount, result.HasNextPage);
    }

    [Fact]
    public async Task Users_Ungrouped_FilterByUngrouped()
    {
        var handler = new ApiHandler(UsersBody);
        await using var provider = await BuildAsync(handler);

        await provider.GetRequiredService<UserService>()
            .GetUsersPageAsync(new UserQuery(Ungrouped: true), page: 1, limit: 50);

        AssertEndpoint(handler, "/v1/users", "ungrouped=true");
    }

    [Fact]
    public async Task Users_WithoutVisibleGroup_FilterByWithoutVisibleGroup()
    {
        var handler = new ApiHandler(UsersBody);
        await using var provider = await BuildAsync(handler);

        await provider.GetRequiredService<UserService>()
            .GetUsersPageAsync(new UserQuery(WithoutVisibleGroup: true), page: 1, limit: 50);

        AssertEndpoint(handler, "/v1/users", "withoutVisibleGroup=true");
    }

    [Fact]
    public async Task Users_Search_FilterBySearchAndNoBucketFlags()
    {
        var handler = new ApiHandler(UsersBody);
        await using var provider = await BuildAsync(handler);

        await provider.GetRequiredService<UserService>()
            .GetUsersPageAsync(new UserQuery(Search: " ann "), page: 1, limit: 50);

        var request = Assert.Single(handler.Requests);
        Assert.Contains("search=ann", request.Query, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ungrouped", request.Query, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("userGroupGuids", request.Query, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Groups_Roots_FilterByRootsOnly()
    {
        var handler = new ApiHandler(GroupsBody);
        await using var provider = await BuildAsync(handler);

        var result = await provider.GetRequiredService<UserService>()
            .GetGroupsPageAsync(new UserGroupQuery(RootsOnly: true), page: 1, limit: 50);

        AssertEndpoint(handler, "/v1/user-groups", "rootsOnly=true");
        AssertPage(result.Items.Select(g => g.Guid), result.TotalCount, result.HasNextPage);
    }

    [Fact]
    public async Task Groups_ChildrenOfAGroup_FilterByParentUserGroupGuid()
    {
        var handler = new ApiHandler(GroupsBody);
        await using var provider = await BuildAsync(handler);

        await provider.GetRequiredService<UserService>()
            .GetGroupsPageAsync(new UserGroupQuery(ParentUserGroupGuid: GroupGuid), page: 1, limit: 50);

        AssertEndpoint(handler, "/v1/user-groups", $"parentUserGroupGuid={GroupGuid}");
    }

    [Fact]
    public async Task Groups_OrphanParent_FilterByWithoutVisibleParentGroup()
    {
        var handler = new ApiHandler(GroupsBody);
        await using var provider = await BuildAsync(handler);

        await provider.GetRequiredService<UserService>()
            .GetGroupsPageAsync(new UserGroupQuery(WithoutVisibleParentGroup: true), page: 1, limit: 50);

        AssertEndpoint(handler, "/v1/user-groups", "withoutVisibleParentGroup=true");
    }

    private static void AssertEndpoint(ApiHandler handler, string path, string filter)
    {
        var request = Assert.Single(handler.Requests);
        Assert.Equal("GET", request.Method);
        Assert.StartsWith(path, request.Path);
        Assert.Contains(filter, request.Query, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("page=1", request.Query, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("limit=50", request.Query, StringComparison.OrdinalIgnoreCase);
    }

    private static void AssertPage(IEnumerable<Guid> guids, int total, bool hasNext)
    {
        Assert.Equal([FirstGuid, SecondGuid], guids);
        Assert.Equal(7, total);
        Assert.True(hasNext);
    }

    private static readonly string UsersBody = $$"""
        {
            "items": [
                { "guid": "{{FirstGuid}}", "nameid": "ann", "isActive": true, "isAdmin": false, "userGroups": ["{{GroupGuid}}"] },
                { "guid": "{{SecondGuid}}", "nameid": "bob", "isActive": true, "isAdmin": false, "userGroups": [] }
            ],
            "totalCount": 7,
            "hasNextPage": true
        }
        """;

    private static readonly string GroupsBody = $$"""
        {
            "items": [
                { "guid": "{{FirstGuid}}", "nameid": "alpha", "isActive": true, "isAdminUserGroup": false },
                { "guid": "{{SecondGuid}}", "nameid": "beta", "isActive": true, "isAdminUserGroup": false }
            ],
            "totalCount": 7,
            "hasNextPage": true
        }
        """;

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

    private sealed class ApiHandler(string body) : HttpMessageHandler
    {
        public List<Recorded> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(new Recorded(request.Method.Method, request.RequestUri!.AbsolutePath, request.RequestUri!.Query));

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }
}
