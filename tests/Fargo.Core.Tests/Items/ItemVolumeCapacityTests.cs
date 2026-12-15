using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Informations;
using NSubstitute;
using UnitsNet;

namespace Fargo.Core.Tests.Items;

public class ItemVolumeCapacityTests
{
    private readonly IItemRepository itemRepository = Substitute.For<IItemRepository>();

    private ItemService Service() => new(itemRepository);

    private static Item Bin(double? maxCubicMeters)
        => Item.CreateItem(Article.NewArticleContainer(
            new Name("Bin"), maxVolume: maxCubicMeters is { } m3 ? Volume.FromCubicMeters(m3) : null));

    private void Holds(Item container, double cubicMeters, int unknown = 0)
        => itemRepository.GetDirectContentsVolumeAsync(container.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ContentsVolume(Volume.FromCubicMeters(cubicMeters), unknown)));

    private static ContentsVolume CubicMeters(double cubicMeters) => new(Volume.FromCubicMeters(cubicMeters), 0);

    [Fact]
    public void TheVolume_IsTheThreeDimensionsMultiplied()
    {
        var article = Article.NewArticle(new Name("Pallet"));
        article.SetMetrics(null, Length.FromMeters(1.2), Length.FromCentimeters(80), Length.FromMeters(2));

        Assert.Equal(1.92, article.Volume!.Value.CubicMeters, 9);
    }

    [Fact]
    public void TheVolume_IsUnknown_WhenADimensionIsMissing()
    {
        var onlyX = Article.NewArticle(new Name("Rod"));
        onlyX.SetMetrics(null, Length.FromMeters(1), null, Length.FromMeters(1));

        Assert.Null(onlyX.Volume);

        var noHeight = Article.NewArticle(new Name("Sheet"));
        noHeight.SetMetrics(null, Length.FromMeters(1), Length.FromMeters(1), null);

        Assert.Null(noHeight.Volume);
        Assert.Null(Article.NewArticle(new Name("Unmeasured")).Volume);
    }

    [Fact]
    public void AContainer_CanHaveAMaximumVolume_ThatMustBePositive()
    {
        var bin = Article.NewArticleContainer(new Name("Bin"), maxVolume: Volume.FromCubicMeters(2));

        Assert.Equal(Volume.FromCubicMeters(2), bin.Container!.MaxVolume);
        Assert.Null(Article.NewArticleContainer(new Name("Open")).Container!.MaxVolume);
        Assert.ThrowsAny<FargoCoreException>(() => Article.NewArticleContainer(new Name("Bad"), maxVolume: Volume.Zero));
        Assert.ThrowsAny<FargoCoreException>(() => Article.NewArticleContainer(new Name("Bad"), maxVolume: Volume.FromCubicMeters(-1)));
    }

    [Fact]
    public void AMaximumVolume_InAnUndefinedUnit_IsRejected()
    {
        Assert.ThrowsAny<FargoCoreException>(
            () => Article.NewArticleContainer(new Name("Bad"), maxVolume: Volume.FromLiters(1)));
    }

    [Fact]
    public async Task WithinTheMaximum_IsAccepted_AndExactlyAtItToo()
    {
        var bin = Bin(2);
        Holds(bin, 1);

        await Service().ValidateVolumeCapacityAsync(bin, CubicMeters(0.5));

        await Service().ValidateVolumeCapacityAsync(bin, CubicMeters(1));
    }

    [Fact]
    public async Task OverTheMaximum_IsRejectedWithTheContainerAndTheVolumes()
    {
        var bin = Bin(2);
        Holds(bin, 1, unknown: 2);

        var exception = await Assert.ThrowsAnyAsync<FargoCoreException>(
            () => Service().ValidateVolumeCapacityAsync(bin, CubicMeters(1.5)));

        Assert.Contains(bin.Guid.ToString(), exception.Message);
        Assert.Contains("2 of the items", exception.Message);
        Assert.Equal(FargoErrorType.InvalidOperation, exception.ErrorType);
    }

    [Fact]
    public async Task AContainerWithoutAMaximumVolume_IsNotChecked()
    {
        var bin = Bin(null);

        await Service().ValidateVolumeCapacityAsync(bin, CubicMeters(1_000_000));

        await itemRepository.DidNotReceiveWithAnyArgs().GetDirectContentsVolumeAsync(default);
    }

    [Fact]
    public void VolumeOf_MultipliesTheVolumeAndReportsAnUnknownOne()
    {
        var pallet = Article.NewArticle(new Name("Pallet"), ArticleTrackingMode.Event);
        pallet.SetMetrics(null, Length.FromMeters(1), Length.FromMeters(2), Length.FromMeters(1));

        Assert.Equal(5, ItemService.VolumeOf(pallet, 2.5).Total.CubicMeters, 9);
        Assert.Equal(0, ItemService.VolumeOf(pallet, 2.5).UnknownVolumeCount);

        var unknown = ItemService.VolumeOf(Article.NewArticle(new Name("Mystery")), 3);
        Assert.Equal(Volume.Zero, unknown.Total);
        Assert.Equal(1, unknown.UnknownVolumeCount);
    }

    [Fact]
    public void APlacedItem_TakesItsOwnVolume_AContainerToo()
    {
        var crate = Item.CreateItem(Article.NewArticleContainer(new Name("Crate")));
        crate.Article.SetMetrics(null, Length.FromMeters(1), Length.FromMeters(1), Length.FromMeters(1));

        Assert.Equal(1, ItemService.GetPlacedVolume(crate).Total.CubicMeters, 9);
    }

    [Fact]
    public void TheUsage_IsTheUsedVolumeOverTheMaximum()
    {
        var usage = new ContainerVolumeUsage(Volume.FromCubicMeters(1.5), Volume.FromCubicCentimeters(2_000_000));

        Assert.Equal(75, usage.UtilizationPercentage!.Value, 6);
        Assert.Equal(150, new ContainerVolumeUsage(Volume.FromCubicMeters(3), Volume.FromCubicMeters(2)).UtilizationPercentage!.Value, 6);
        Assert.Null(new ContainerVolumeUsage(Volume.FromCubicMeters(3), null).UtilizationPercentage);
    }
}
