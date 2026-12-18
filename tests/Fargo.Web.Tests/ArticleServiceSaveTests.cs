using Fargo.Client.Authentication;
using Fargo.Client.ErrorHandling;
using Fargo.Client.Extensions;
using Fargo.Client.Factories;
using Fargo.Web.Articles;
using Fargo.Web.Authentication;
using Fargo.Web.Common;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

namespace Fargo.Web.Tests;

public class ArticleServiceSaveTests
{
    private static readonly Guid ArticleGuid = Guid.NewGuid();
    private static readonly Guid PartitionA = Guid.NewGuid();
    private static readonly Guid PartitionB = Guid.NewGuid();

    private static ArticleEditModel Original() => new()
    {
        Name = "Bolt",
        Mass = "8 g",
        Partitions = [new(PartitionA, "A")]
    };

    [Fact]
    public async Task ShouldSendOnlyTheChangedFieldsWithPatch()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        var edited = Original();
        edited.Name = "Hex bolt";

        var result = await provider.GetRequiredService<ArticleService>()
            .SaveAsync(ArticleGuid, ArticleChangesBuilder.Build(Original(), edited));

        Assert.True(result.Success);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("PATCH", request.Method);
        Assert.EndsWith($"/v1/articles/{ArticleGuid}", request.Path, StringComparison.OrdinalIgnoreCase);

        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal("Hex bolt", body.RootElement.GetProperty("name").GetString());
        Assert.False(body.RootElement.TryGetProperty("mass", out _));
    }

    [Fact]
    public async Task ShouldSendFieldsThenPartitions()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        var edited = Original();
        edited.Name = "Hex bolt";
        edited.Partitions = [new(PartitionB, "B")];

        var result = await provider.GetRequiredService<ArticleService>()
            .SaveAsync(ArticleGuid, ArticleChangesBuilder.Build(Original(), edited));

        Assert.True(result.Success);
        Assert.Equal(["PATCH", "PUT"], handler.Requests.Select(r => r.Method));
        Assert.EndsWith("/partitions", handler.Requests[1].Path);

        using var partitions = JsonDocument.Parse(handler.Requests[1].Body);
        Assert.Equal(PartitionB, partitions.RootElement.GetProperty("partitionsToAdd")[0].GetGuid());
        Assert.Equal(PartitionA, partitions.RootElement.GetProperty("partitionsToRemove")[0].GetGuid());
    }

    [Fact]
    public async Task OneTopic_ShouldBeOneRequest()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        var edited = Original();
        edited.Name = "Hex bolt";
        edited.Partitions = [new(PartitionB, "B")];

        await provider.GetRequiredService<ArticleService>()
            .SaveAsync(ArticleGuid, ArticleChangesBuilder.Build(Original(), edited, ArticleTabs.General));

        Assert.Equal("PATCH", Assert.Single(handler.Requests).Method);
    }

    [Fact]
    public async Task SetActive_ShouldSendOnlyTheActiveState()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        await provider.GetRequiredService<ArticleService>().SetActiveAsync(ArticleGuid, false);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("PUT", request.Method);
        Assert.EndsWith("/is-active", request.Path);
        using var body = JsonDocument.Parse(request.Body);
        Assert.False(body.RootElement.GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task AFailedPart_ShouldStopTheSaveAndReportWhatWasSaved()
    {
        var handler = new ApiHandler { FailPartitionsWith = HttpStatusCode.Forbidden };
        await using var provider = await BuildAsync(handler);

        var edited = Original();
        edited.Name = "Hex bolt";
        edited.Partitions = [new(PartitionB, "B")];

        var result = await provider.GetRequiredService<ArticleService>()
            .SaveAsync(ArticleGuid, ArticleChangesBuilder.Build(Original(), edited));

        Assert.False(result.Success);
        Assert.Equal([ArticleSavePart.Fields], result.Saved);
        Assert.Equal(ArticleSavePart.Partitions, result.Failed);
        Assert.IsType<ForbiddenApiException>(result.Error);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task Delete_ShouldSendADeleteForTheArticle()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        await provider.GetRequiredService<ArticleService>().DeleteAsync(ArticleGuid);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("DELETE", request.Method);
        Assert.EndsWith($"/articles/{ArticleGuid}", request.Path);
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

    private sealed record Recorded(string Method, string Path, string Body);

    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<Recorded> Requests { get; } = [];

        public HttpStatusCode? FailPartitionsWith { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            var path = request.RequestUri!.AbsolutePath;

            Requests.Add(new Recorded(request.Method.Method, path, body));

            if (FailPartitionsWith is { } status && path.EndsWith("/partitions", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(status)
                {
                    Content = new StringContent(
                        $$"""{"title":"Denied","status":{{(int)status}}}""", Encoding.UTF8, "application/problem+json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }
    }
}
