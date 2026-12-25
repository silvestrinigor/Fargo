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
/// A drop on the top level of the Users tree: a group loses its parent, and a user only leaves the group it was dragged
/// from.
/// </summary>
public class UserMoveServiceTests
{
    private static readonly Guid GroupGuid = Guid.NewGuid();
    private static readonly Guid ParentGuid = Guid.NewGuid();
    private static readonly Guid UserGuid = Guid.NewGuid();

    [Fact]
    public async Task MoveGroupAsync_WithoutAParent_ShouldRemoveTheParent()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        await provider.GetRequiredService<UserService>().MoveGroupAsync(GroupGuid, null);

        var request = Assert.Single(handler.Requests, r => r.Method != "GET");
        Assert.Equal("DELETE", request.Method);
        Assert.Equal($"/v1/user-groups/{GroupGuid}/parent", request.Path, ignoreCase: true);
    }

    [Fact]
    public async Task MoveGroupAsync_WithAParent_ShouldSetIt()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        await provider.GetRequiredService<UserService>().MoveGroupAsync(GroupGuid, ParentGuid);

        var request = Assert.Single(handler.Requests, r => r.Method != "GET");
        Assert.Equal("PUT", request.Method);
        Assert.Contains(ParentGuid.ToString(), request.Body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task MoveUserToGroupAsync_WithoutATarget_ShouldOnlyLeaveTheGroupItWasDraggedFrom()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        await provider.GetRequiredService<UserService>().MoveUserToGroupAsync(UserGuid, GroupGuid, null);

        var request = Assert.Single(handler.Requests, r => r.Method != "GET");
        Assert.StartsWith($"/v1/users/{UserGuid}", request.Path, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(GroupGuid.ToString(), request.Body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(ParentGuid.ToString(), request.Body, StringComparison.OrdinalIgnoreCase);
        Assert.Matches("\"userGroupsToAdd\"\\s*:\\s*\\[\\s*\\]", request.Body);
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

    private sealed record Recorded(string Method, string Path, string Body);

    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<Recorded> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);

            Requests.Add(new Recorded(request.Method.Method, request.RequestUri!.AbsolutePath, body));

            return new HttpResponseMessage(request.Method == HttpMethod.Get ? HttpStatusCode.OK : HttpStatusCode.NoContent)
            {
                Content = new StringContent(
                    request.Method == HttpMethod.Get ? """{"permissions":[],"partitions":[]}""" : string.Empty,
                    Encoding.UTF8,
                    "application/json")
            };
        }
    }
}
