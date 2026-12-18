using Fargo.Client.Authentication;
using Fargo.Client.ErrorHandling;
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
using System.Text.Json;

namespace Fargo.Web.Tests;

public class PartitionServiceTests
{
    private static readonly Guid PartitionGuid = Guid.NewGuid();
    private static readonly Guid NewParent = Guid.NewGuid();

    [Fact]
    public async Task GetAll_ShouldReadEveryPage()
    {
        var handler = new ApiHandler { Pages = 3 };
        await using var provider = await BuildAsync(handler);

        var partitions = await provider.GetRequiredService<PartitionService>().GetAllAsync();

        Assert.Equal(3, partitions.Count);
        Assert.Equal(3, handler.Requests.Count(r => r.Method == "GET" && r.Path.EndsWith("/partitions", StringComparison.Ordinal)));
        Assert.All(handler.Requests, r => Assert.Contains("limit=1000", r.Query, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Save_ShouldSendTheFieldsThenTheParent()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        var result = await provider.GetRequiredService<PartitionService>().SaveAsync(
            PartitionGuid, new PartitionChanges(new() { Name = "Renamed" }, NewParent));

        Assert.True(result.Success);
        Assert.Equal(["PATCH", "PUT"], handler.Requests.Select(r => r.Method));
        Assert.EndsWith("/parent", handler.Requests[1].Path);
        using var body = JsonDocument.Parse(handler.Requests[1].Body);
        Assert.Equal(NewParent, body.RootElement.GetProperty("parentPartitionGuid").GetGuid());
    }

    [Fact]
    public async Task AFailedPart_ShouldStopTheSaveAndReportWhatWasSaved()
    {
        var handler = new ApiHandler { FailParentWith = HttpStatusCode.UnprocessableEntity };
        await using var provider = await BuildAsync(handler);

        var result = await provider.GetRequiredService<PartitionService>().SaveAsync(
            PartitionGuid, new PartitionChanges(new() { Name = "Renamed" }, NewParent));

        Assert.False(result.Success);
        Assert.Equal([PartitionSavePart.Fields], result.Saved);
        Assert.Equal(PartitionSavePart.Parent, result.Failed);
        Assert.IsType<UnprocessableEntityApiException>(result.Error);
    }

    [Fact]
    public async Task Create_ShouldSendTheParentAndForgetTheCachedAccess()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);
        var service = provider.GetRequiredService<PartitionService>();
        var access = provider.GetRequiredService<UserAccessService>();

        await access.GetAsync();

        var guid = await service.CreateAsync(new PartitionCreateModel { Name = " Receiving ", ParentGuid = NewParent });

        await access.GetAsync();

        Assert.Equal(PartitionGuid, guid);
        var post = Assert.Single(handler.Requests, r => r.Method == "POST");
        using var body = JsonDocument.Parse(post.Body);
        Assert.Equal("Receiving", body.RootElement.GetProperty("name").GetString());
        Assert.Equal(NewParent, body.RootElement.GetProperty("parentPartitionGuid").GetGuid());

        // Read once before the create and again after it, since the create dropped the cached access.
        Assert.Equal(2, handler.Requests.Count(r => r.Path.EndsWith("/identity/access", StringComparison.Ordinal)));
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

    private sealed record Recorded(string Method, string Path, string Query, string Body);

    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<Recorded> Requests { get; } = [];

        public int Pages { get; init; } = 1;

        public HttpStatusCode? FailParentWith { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            var uri = request.RequestUri!;

            Requests.Add(new Recorded(request.Method.Method, uri.AbsolutePath, uri.Query, body));

            if (uri.AbsolutePath.EndsWith("/identity/access", StringComparison.Ordinal))
            {
                return Json("""{"permissions":[15,52],"partitions":[]}""");
            }

            if (request.Method == HttpMethod.Get && uri.AbsolutePath.EndsWith("/partitions", StringComparison.Ordinal))
            {
                var page = int.Parse(System.Web.HttpUtility.ParseQueryString(uri.Query)["page"] ?? "1");

                return Json($$"""{"items":[{"guid":"{{Guid.NewGuid()}}","name":"P{{page}}","description":"","parentPartitionGuid":null,"isGlobalPartition":true}],"totalCount":{{Pages}},"hasNextPage":{{(page < Pages ? "true" : "false")}}}""");
            }

            if (request.Method == HttpMethod.Post)
            {
                return Json($"\"{PartitionGuid}\"", HttpStatusCode.Created);
            }

            if (FailParentWith is { } status && uri.AbsolutePath.EndsWith("/parent", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(status)
                {
                    Content = new StringContent($$"""{"title":"Refused","status":{{(int)status}}}""", Encoding.UTF8, "application/problem+json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK)
            => new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}
