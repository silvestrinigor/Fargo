using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Fargo.Client.Authentication;
using Fargo.Client.ErrorHandling;
using Fargo.Client.Extensions;
using Fargo.Client.Factories;
using Fargo.Web.Articles;
using Fargo.Web.Authentication;
using Fargo.Web.Common;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.Web.Tests;

public class ArticleCreateTests
{
    private static readonly Guid PartitionA = Guid.NewGuid();
    private static readonly Guid Created = Guid.NewGuid();

    [Fact]
    public void Build_ShouldLeaveOutEmptyOptionalFields()
    {
        var dto = ArticleCreateRequestBuilder.Build(new ArticleCreateModel { Name = "  Bolt ", ExternalId = " " });

        Assert.Equal("Bolt", dto.Name);
        Assert.Null(dto.ExternalId);
        Assert.Null(dto.Color);
        Assert.Null(dto.PartitionsToAdd);
        Assert.Equal(ArticleCreateModel.EntityTracking, dto.TrackingMode);
    }

    [Fact]
    public void Build_ShouldSendOnlyTheCreationFields()
    {
        var dto = ArticleCreateRequestBuilder.Build(new ArticleCreateModel
        {
            Name = "Sand",
            ExternalId = "7890",
            Color = "#a1b2c3",
            TrackingMode = ArticleCreateModel.EventTracking,
            Partitions = [new NamedReference(PartitionA, "A")]
        });

        Assert.Equal("7890", dto.ExternalId);
        Assert.Equal("#A1B2C3", dto.Color);
        Assert.Equal(ArticleCreateModel.EventTracking, dto.TrackingMode);
        Assert.Equal([PartitionA], dto.PartitionsToAdd!.Select(p => p!.Value));

        // Set afterwards by editing the article.
        Assert.Null(dto.Description);
        Assert.Null(dto.Mass);
        Assert.Null(dto.Dimension);
        Assert.Null(dto.ShelfLife);
        Assert.Null(dto.UnitValueScore);
    }

    [Theory]
    [InlineData("#1A2B3C", true)]
    [InlineData("#abcdef", true)]
    [InlineData("1A2B3C", false)]
    [InlineData("#12345", false)]
    [InlineData("#GGGGGG", false)]
    public void Color_ShouldBeHashAndSixHexDigits(string color, bool valid)
    {
        var model = new ArticleCreateModel { Name = "Bolt", Color = color };

        var results = new List<ValidationResult>();
        var ok = Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);

        Assert.Equal(valid, ok);
    }

    [Fact]
    public void HasInput_ShouldIgnoreTheDefaults()
    {
        Assert.False(new ArticleCreateModel().HasInput);
        Assert.True(new ArticleCreateModel { Name = "B" }.HasInput);
        Assert.True(new ArticleCreateModel { TrackingMode = ArticleCreateModel.EventTracking }.HasInput);
    }

    [Fact]
    public void CreateOptions_ShouldOfferOnlyWhatTheUserMayCreate()
    {
        var withCreate = new UserAccess(new HashSet<int> { FargoPermissions.CreateArticle }, new HashSet<Guid>());
        var withoutCreate = new UserAccess(new HashSet<int> { FargoPermissions.ReadArticle }, new HashSet<Guid>());

        Assert.Equal(typeof(Fargo.Web.Components.Articles.ArticleCreatePanel), Assert.Single(CreateOptions.For(withCreate)).Form);
        Assert.Empty(CreateOptions.For(withoutCreate));
        Assert.Empty(CreateOptions.For(UserAccess.None));
        Assert.Equal(1, FargoPermissions.CreateArticle);
    }

    [Fact]
    public async Task CreateAsync_ShouldPostToArticlesAndReturnTheNewIdentifier()
    {
        var handler = new CreateHandler(HttpStatusCode.Created);
        await using var provider = await BuildAsync(handler);

        var guid = await provider.GetRequiredService<ArticleService>().CreateAsync(new ArticleCreateModel { Name = "Bolt" });

        Assert.Equal(Created, guid);
        Assert.Equal("POST", handler.Method);
        Assert.EndsWith("/v1/articles", handler.Path);
        using var body = JsonDocument.Parse(handler.Body!);
        Assert.Equal("Bolt", body.RootElement.GetProperty("name").GetString());
    }

    [Fact]
    public async Task CreateAsync_ShouldSurfaceARefusalAsATypedException()
    {
        var handler = new CreateHandler(HttpStatusCode.Forbidden);
        await using var provider = await BuildAsync(handler);

        await Assert.ThrowsAsync<ForbiddenApiException>(
            () => provider.GetRequiredService<ArticleService>().CreateAsync(new ArticleCreateModel { Name = "Bolt" }));
    }

    private static async Task<ServiceProvider> BuildAsync(HttpMessageHandler handler)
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

    private sealed class CreateHandler(HttpStatusCode status) : HttpMessageHandler
    {
        public string? Method { get; private set; }

        public string Path { get; private set; } = string.Empty;

        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Method = request.Method.Method;
            Path = request.RequestUri!.AbsolutePath;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);

            return status == HttpStatusCode.Created
                ? new HttpResponseMessage(status)
                {
                    Content = new StringContent($"\"{Created}\"", Encoding.UTF8, "application/json")
                }
                : new HttpResponseMessage(status)
                {
                    Content = new StringContent($$"""{"title":"Denied","status":{{(int)status}}}""", Encoding.UTF8, "application/problem+json")
                };
        }
    }
}