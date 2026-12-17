using System.Net;
using System.Security.Claims;
using System.Text;
using Fargo.Client.Authentication;
using Fargo.Client.Extensions;
using Fargo.Client.Factories;
using Fargo.Web.Articles;
using Fargo.Web.Authentication;
using Fargo.Web.Common;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.Web.Tests;

public class ArticleServiceHistoryTests
{
    private static readonly Guid ArticleGuid = Guid.NewGuid();
    private static readonly Guid NewerEvent = Guid.NewGuid();
    private static readonly Guid OlderEvent = Guid.NewGuid();

    [Fact]
    public async Task ShouldQueryTheArticleEventsEndpointFilteredByArticleAndNewestFirst()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        await provider.GetRequiredService<ArticleService>().GetHistoryAsync(ArticleGuid, page: 1, limit: 50);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("GET", request.Method);
        Assert.StartsWith("/v1/article-events", request.Path);
        Assert.Contains($"articleGuid={ArticleGuid}", request.Query, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("sort=-occurredat", request.Query, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("page=1", request.Query, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("limit=50", request.Query, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ShouldMapEntriesAndHasNextPageInTheOrderTheApiReturns()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        var page = await provider.GetRequiredService<ArticleService>().GetHistoryAsync(ArticleGuid, page: 1, limit: 50);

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
        services.AddSingleton<ArticleService>();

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
                        { "guid": "{{NewerEvent}}", "articleGuid": "{{ArticleGuid}}", "eventType": 2, "occurredAt": "2024-02-01T10:00:00Z" },
                        { "guid": "{{OlderEvent}}", "articleGuid": "{{ArticleGuid}}", "eventType": 1, "occurredAt": "2024-01-01T10:00:00Z" }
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
