using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Articles;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Persistence.Repositories;
using Fargo.Application.Queries.Items;
using Fargo.Application.Tests.Common;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Informations;
using NSubstitute;
using UnitsNet;

namespace Fargo.Application.Tests.Items;

public class ItemContainerUsageQueryHandlerTests
{
    private static readonly DateTimeOffset CalculatedAt = new(2026, 3, 1, 8, 0, 0, TimeSpan.Zero);

    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IItemQueryRepository itemQueryRepository = Substitute.For<IItemQueryRepository>();
    private readonly IArticleQueryRepository articleQueryRepository = Substitute.For<IArticleQueryRepository>();
    private readonly IItemRepository itemRepository = Substitute.For<IItemRepository>();
    private readonly TestCurrentActor currentActor = new();

    private ItemContainerUsageQueryHandler CreateHandler()
        => new(
            ActorTestFactory.Resolver(userRepository),
            itemQueryRepository,
            articleQueryRepository,
            itemRepository,
            currentActor);

    private static ArticleDto Article(Guid guid, ArticleType type, Mass? maxMass, Volume? maxVolume = null)
        => new(
            guid,
            new Name("Article"),
            new Description(""),
            type,
            ArticleTrackingMode.Entity,
            true,
            null,
            null,
            null,
            null,
            new ArticleDimensionDto(),
            null,
            null,
            null,
            type == ArticleType.Container ? new ArticleContainerDto(maxMass, null, maxVolume) : null,
            null,
            []);

    private Guid StubContainer(Mass? maxMass, ContainerContents? contents, ArticleType type = ArticleType.Container, Volume? maxVolume = null)
    {
        var itemGuid = Guid.NewGuid();
        var articleGuid = Guid.NewGuid();

        itemQueryRepository
            .GetInfoByGuidAsync(itemGuid, Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ItemDto?>(new ItemDto(itemGuid, articleGuid, null, false, [], null, Description.Empty)));
        articleQueryRepository
            .GetInfoByGuidAsync(articleGuid, Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ArticleDto?>(Article(articleGuid, type, maxMass, maxVolume)));
        itemRepository
            .GetContainerContentsAsync(itemGuid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(contents));

        return itemGuid;
    }

    private static ContainerContents Contents(double grams, int unknown = 0, double cubicMeters = 0, int unknownVolume = 0)
        => new(
            new ContentsMass(Mass.FromGrams(grams), unknown),
            new ContentsVolume(Volume.FromCubicMeters(cubicMeters), unknownVolume),
            CalculatedAt);

    [Fact]
    public async Task ReportsTheUsedMass_AgainstTheMaximum_InTheUnitOfTheMaximum()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReadItem]);
        var guid = StubContainer(Mass.FromKilograms(2), Contents(1250.5));

        var result = await CreateHandler().HandleAsync(new ItemContainerUsageQuery(guid));

        Assert.NotNull(result);
        Assert.Equal(guid, result.ContainerGuid);
        Assert.Equal(1.2505, result.Mass.Used.Kilograms, 6);
        Assert.Equal(Mass.FromKilograms(2), result.Mass.Maximum);
        Assert.Equal(62.525, result.Mass.UtilizationPercentage!.Value, 6);
        Assert.False(result.ContainsItemsWithoutMass);
        Assert.Equal(CalculatedAt, result.CalculatedAt);
    }

    [Fact]
    public async Task ReportsTheUsedVolume_AgainstTheMaximumVolume_InTheUnitOfTheMaximum()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReadItem]);
        var guid = StubContainer(null, Contents(1, cubicMeters: 1.5), maxVolume: Volume.FromCubicCentimeters(2_000_000));

        var result = await CreateHandler().HandleAsync(new ItemContainerUsageQuery(guid));

        Assert.NotNull(result);
        Assert.Equal(1_500_000, result.Volume.Used.CubicCentimeters, 6);
        Assert.Equal(Volume.FromCubicCentimeters(2_000_000), result.Volume.Maximum);
        Assert.Equal(75, result.Volume.UtilizationPercentage!.Value, 6);
        Assert.False(result.ContainsItemsWithoutVolume);
    }

    [Fact]
    public async Task WithoutAMaximumVolume_HasNoVolumeUtilization_AndReportsCubicMeters()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReadItem]);
        var guid = StubContainer(null, Contents(1, cubicMeters: 2.5, unknownVolume: 3));

        var result = await CreateHandler().HandleAsync(new ItemContainerUsageQuery(guid));

        Assert.Null(result!.Volume.Maximum);
        Assert.Null(result.Volume.UtilizationPercentage);
        Assert.Equal(2.5, result.Volume.Used.CubicMeters, 6);
        Assert.True(result.ContainsItemsWithoutVolume);
        Assert.False(result.ContainsItemsWithoutMass);
    }

    [Fact]
    public async Task WithoutAMaximum_HasNoUtilization_AndReportsKilograms()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReadItem]);
        var guid = StubContainer(null, Contents(2500));

        var result = await CreateHandler().HandleAsync(new ItemContainerUsageQuery(guid));

        Assert.NotNull(result);
        Assert.Null(result.Mass.Maximum);
        Assert.Null(result.Mass.UtilizationPercentage);
        Assert.Equal(2.5, result.Mass.Used.Kilograms, 6);
    }

    [Fact]
    public async Task AnOverFullContainer_IsAboveOneHundredPercent()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReadItem]);
        var guid = StubContainer(Mass.FromKilograms(1), Contents(1500));

        var result = await CreateHandler().HandleAsync(new ItemContainerUsageQuery(guid));

        Assert.Equal(150, result!.Mass.UtilizationPercentage!.Value, 6);
    }

    [Fact]
    public async Task ItemsWithoutMass_AreFlagged()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReadItem]);
        var guid = StubContainer(null, Contents(100, unknown: 2));

        var result = await CreateHandler().HandleAsync(new ItemContainerUsageQuery(guid));

        Assert.True(result!.ContainsItemsWithoutMass);
    }

    [Fact]
    public async Task AnItemThatDoesNotExist_OrIsNotVisible_IsNull()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReadItem]);

        Assert.Null(await CreateHandler().HandleAsync(new ItemContainerUsageQuery(Guid.NewGuid())));
        await itemRepository.DidNotReceiveWithAnyArgs().GetContainerContentsAsync(default);
    }

    [Fact]
    public async Task TheCallersPartitions_FilterTheItem()
    {
        var partition = Guid.NewGuid();
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReadItem], [partition]);
        var guid = StubContainer(null, Contents(1));

        await CreateHandler().HandleAsync(new ItemContainerUsageQuery(guid));

        await itemQueryRepository.Received(1).GetInfoByGuidAsync(
            guid,
            Arg.Is<IReadOnlyCollection<Guid>?>(partitions => partitions!.Contains(partition)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AnItemThatIsNotAContainer_IsRejected()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReadItem]);
        var guid = StubContainer(null, null, ArticleType.Default);

        var exception = await Assert.ThrowsAnyAsync<FargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemContainerUsageQuery(guid)));

        Assert.Equal(FargoErrorType.InvalidOperation, exception.ErrorType);
    }

    [Fact]
    public async Task AContainerDeletedMeanwhile_IsNull()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReadItem]);
        var guid = StubContainer(null, null);

        Assert.Null(await CreateHandler().HandleAsync(new ItemContainerUsageQuery(guid)));
    }

    [Fact]
    public async Task WithoutTheReadPermission_IsDenied()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: []);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemContainerUsageQuery(Guid.NewGuid())));
    }

    [Fact]
    public async Task WithoutAnActor_Throws()
    {
        ActorTestFactory.ConfigureMissingActor(userRepository, currentActor.Guid);

        await Assert.ThrowsAsync<ActorNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemContainerUsageQuery(Guid.NewGuid())));
    }
}
