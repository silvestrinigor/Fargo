using Fargo.Client.Authentication;
using Fargo.Client.ErrorHandling;
using Fargo.Client.Extensions;
using Fargo.Client.Factories;
using Fargo.Web.Articles;
using Fargo.Web.Authentication;
using Fargo.Web.Common;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

namespace Fargo.Web.Tests;

public class ArticleCreateTests
{
    private static readonly Guid PartitionA = Guid.NewGuid();
    private static readonly Guid Created = Guid.NewGuid();

    private static readonly ArticlePick EntityArticle = new(Guid.NewGuid(), "Bolt", 1, ArticleCreateModel.EntityTracking);
    private static readonly ArticlePick EventArticle = new(Guid.NewGuid(), "Sand", 1, ArticleCreateModel.EventTracking);

    [Fact]
    public void Build_Default_ShouldLeaveOutEmptyOptionalFields()
    {
        var request = ArticleCreateRequestBuilder.Build(new ArticleCreateModel { Name = "  Bolt ", ExternalId = " " });

        var dto = Assert.IsType<Fargo.Client.Models.ArticleCreateDto>(request.Body);
        Assert.Equal("Bolt", dto.Name);
        Assert.Null(dto.ExternalId);
        Assert.Null(dto.Color);
        Assert.Null(dto.PartitionsToAdd);
        Assert.Equal(ArticleCreateModel.EntityTracking, dto.TrackingMode);
    }

    [Fact]
    public void Build_Default_ShouldSendOnlyTheCreationFields()
    {
        var request = ArticleCreateRequestBuilder.Build(new ArticleCreateModel
        {
            Name = "Sand",
            ExternalId = "7890",
            TrackingMode = ArticleCreateModel.EventTracking,
            Partitions = [new NamedReference(PartitionA, "A")]
        });

        var dto = Assert.IsType<Fargo.Client.Models.ArticleCreateDto>(request.Body);
        Assert.Equal("7890", dto.ExternalId);
        Assert.Equal(ArticleCreateModel.EventTracking, dto.TrackingMode);
        Assert.Equal([PartitionA], dto.PartitionsToAdd!.Select(p => p!.Value));

        // Set afterwards by editing the article.
        Assert.Null(dto.Color);
        Assert.Null(dto.Description);
        Assert.Null(dto.Mass);
    }

    [Fact]
    public void Build_Variation_ShouldSendItsSource()
    {
        var dto = Assert.IsType<Fargo.Client.Models.ArticleCreateVariationDto>(ArticleCreateRequestBuilder.Build(
            new ArticleCreateModel { Type = ArticleCreateModel.VariationType, Name = "Bolt A2", Source = EntityArticle }).Body);

        Assert.Equal(EntityArticle.Guid, dto.FromArticleGuid);
    }

    [Fact]
    public void Build_Pack_ShouldSendItsSourceAndQuantity()
    {
        var dto = Assert.IsType<Fargo.Client.Models.ArticleCreatePackDto>(ArticleCreateRequestBuilder.Build(
            new ArticleCreateModel { Type = ArticleCreateModel.PackType, Name = "Box", Source = EntityArticle, PackQuantity = 100 }).Body);

        Assert.Equal(EntityArticle.Guid, dto.FromArticleGuid);
        Assert.Equal(100, dto.Quantity!.Double);
    }

    [Fact]
    public void Build_Pack_ShouldFollowItsSourceByDefault()
    {
        var dto = Assert.IsType<Fargo.Client.Models.ArticleCreatePackDto>(ArticleCreateRequestBuilder.Build(
            new ArticleCreateModel { Type = ArticleCreateModel.PackType, Name = "Box", Source = EventArticle, PackQuantity = 50 }).Body);

        Assert.Null(dto.TrackingMode);
    }

    [Fact]
    public void Build_EntityPackOfAnEventSource_ShouldSendEntityTracking()
    {
        var dto = Assert.IsType<Fargo.Client.Models.ArticleCreatePackDto>(ArticleCreateRequestBuilder.Build(
            new ArticleCreateModel
            {
                Type = ArticleCreateModel.PackType,
                Name = "Box",
                Source = EventArticle,
                PackQuantity = 50,
                PackTrackingMode = ArticleCreateModel.EntityTracking
            }).Body);

        Assert.Equal(1, dto.TrackingMode);
        Assert.Equal(ArticleCreateModel.EntityTracking, dto.TrackingMode);
    }

    [Fact]
    public void Build_Kit_ShouldSendEveryComponentWithItsQuantity()
    {
        var model = new ArticleCreateModel { Type = ArticleCreateModel.KitType, Name = "Kit" };
        model.KitComponents.Add(new KitLine(EntityArticle) { Quantity = 2 });

        var dto = Assert.IsType<Fargo.Client.Models.ArticleCreateKitDto>(ArticleCreateRequestBuilder.Build(model).Body);

        var component = Assert.Single(dto.KitComponents!);
        Assert.Equal(EntityArticle.Guid, component.ArticleGuid);
        Assert.Equal(2, component.Quantity!.Double);
    }

    [Fact]
    public void Build_Container_ShouldSendItsLimitsAndAllowedArticles()
    {
        var model = new ArticleCreateModel { Type = ArticleCreateModel.ContainerType, Name = "Bin", MaxMass = "25 kg", MaxVolume = " " };
        model.AllowedArticles.Add(new AllowedLine(EntityArticle) { MaxQuantity = 10 });
        model.AllowedArticles.Add(new AllowedLine(EventArticle));

        var dto = Assert.IsType<Fargo.Client.Models.ArticleCreateContainerDto>(ArticleCreateRequestBuilder.Build(model).Body);

        Assert.Equal("25 kg", dto.MaxMass);
        Assert.Null(dto.MaxVolume);
        Assert.Equal(10, dto.AllowedArticles![0].MaxQuantity!.Double);
        Assert.Null(dto.AllowedArticles[1].MaxQuantity);
    }

    [Theory]
    [InlineData(ArticleCreateModel.VariationType)]
    [InlineData(ArticleCreateModel.PackType)]
    public void ASourceType_WithoutASource_ShouldBeInvalid(int type)
        => Assert.Contains(Errors(new ArticleCreateModel { Type = type, Name = "X", PackQuantity = 1 }), e => e.MemberNames.Contains("Source"));

    [Fact]
    public void APack_ShouldNeedAQuantityAboveZero()
        => Assert.Contains(Errors(new ArticleCreateModel { Type = ArticleCreateModel.PackType, Name = "X", Source = EntityArticle, PackQuantity = 0 }),
            e => e.MemberNames.Contains("PackQuantity"));

    [Fact]
    public void AVariation_OfAContainer_ShouldBeRefused()
    {
        var container = new ArticlePick(Guid.NewGuid(), "Pallet", ArticleCreateModel.ContainerType, ArticleCreateModel.EntityTracking);

        Assert.Contains(Errors(new ArticleCreateModel { Type = ArticleCreateModel.VariationType, Name = "X", Source = container }),
            e => e.ErrorMessage == Fargo.Web.Resources.ValidationText.VariationOfContainer);
    }

    [Fact]
    public void APack_OfAContainer_ShouldBeAllowed()
    {
        var container = new ArticlePick(Guid.NewGuid(), "Tote", ArticleCreateModel.ContainerType, ArticleCreateModel.EntityTracking);

        Assert.Empty(Errors(new ArticleCreateModel { Type = ArticleCreateModel.PackType, Name = "X", Source = container, PackQuantity = 10 }));
    }

    [Fact]
    public void APack_OfAnEntitySource_ShouldNeedAWholeQuantity()
        => Assert.Contains(Errors(new ArticleCreateModel { Type = ArticleCreateModel.PackType, Name = "X", Source = EntityArticle, PackQuantity = 1.5 }),
            e => e.ErrorMessage == Fargo.Web.Resources.ValidationText.PackEntityQuantityWhole);

    [Fact]
    public void APack_OfAnEventSource_MayHaveAFractionalQuantity()
        => Assert.Empty(Errors(new ArticleCreateModel { Type = ArticleCreateModel.PackType, Name = "X", Source = EventArticle, PackQuantity = 2.5 }));

    [Fact]
    public void AKit_WithAFractionalEntityComponent_ShouldBeRefused()
    {
        var model = new ArticleCreateModel { Type = ArticleCreateModel.KitType, Name = "X" };
        model.KitComponents.Add(new KitLine(EntityArticle) { Quantity = 2.5 });

        Assert.Contains(Errors(model), e => e.ErrorMessage == Fargo.Web.Resources.ValidationText.KitEntityQuantityWhole);
    }

    [Fact]
    public void AKit_WithAFractionalEventComponent_ShouldBeAllowed()
    {
        var model = new ArticleCreateModel { Type = ArticleCreateModel.KitType, Name = "X" };
        model.KitComponents.Add(new KitLine(EventArticle) { Quantity = 2.5 });

        Assert.Empty(Errors(model));
    }

    [Fact]
    public void AKit_ShouldNeedComponentsTrackedTheSameWay()
    {
        // Assert against the neutral (English) validation text, so the test is stable whatever the machine culture.
        System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.InvariantCulture;

        var empty = new ArticleCreateModel { Type = ArticleCreateModel.KitType, Name = "Kit" };
        var mixed = new ArticleCreateModel { Type = ArticleCreateModel.KitType, Name = "Kit" };
        mixed.KitComponents.Add(new KitLine(EntityArticle));
        mixed.KitComponents.Add(new KitLine(EventArticle));

        Assert.Contains(Errors(empty), e => e.MemberNames.Contains("KitComponents"));
        Assert.Contains(Errors(mixed), e => e.ErrorMessage!.Contains("tracked the same way"));
    }

    [Fact]
    public void AContainer_ShouldAllowAMaxQuantityOnlyForEntityTrackedArticles()
    {
        var model = new ArticleCreateModel { Type = ArticleCreateModel.ContainerType, Name = "Bin" };
        model.AllowedArticles.Add(new AllowedLine(EventArticle) { MaxQuantity = 5 });

        Assert.Contains(Errors(model), e => e.MemberNames.Contains("AllowedArticles"));
    }

    [Fact]
    public void AValidModel_OfEveryType_ShouldHaveNoErrors()
    {
        var kit = new ArticleCreateModel { Type = ArticleCreateModel.KitType, Name = "Kit" };
        kit.KitComponents.Add(new KitLine(EntityArticle));

        Assert.Empty(Errors(new ArticleCreateModel { Name = "Bolt" }));
        Assert.Empty(Errors(new ArticleCreateModel { Type = ArticleCreateModel.PackType, Name = "Box", Source = EntityArticle, PackQuantity = 6 }));
        Assert.Empty(Errors(kit));
        Assert.Empty(Errors(new ArticleCreateModel { Type = ArticleCreateModel.ContainerType, Name = "Bin", MaxVolume = "1.5 m3" }));
    }

    private static List<ValidationResult> Errors(ArticleCreateModel model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void HasInput_ShouldIgnoreTheDefaults()
    {
        Assert.False(new ArticleCreateModel().HasInput);
        Assert.True(new ArticleCreateModel { Name = "B" }.HasInput);
        Assert.True(new ArticleCreateModel { TrackingMode = ArticleCreateModel.EventTracking }.HasInput);
        Assert.True(new ArticleCreateModel { Type = ArticleCreateModel.KitType }.HasInput);
        Assert.True(new ArticleCreateModel { PackTrackingMode = ArticleCreateModel.EntityTracking }.HasInput);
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
