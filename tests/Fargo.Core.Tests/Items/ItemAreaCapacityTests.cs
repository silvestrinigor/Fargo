using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Informations;
using NSubstitute;
using UnitsNet;

namespace Fargo.Core.Tests.Items;

public class ItemAreaCapacityTests
{
    private readonly IItemRepository itemRepository = Substitute.For<IItemRepository>();

    private ItemService Service() => new(itemRepository);

    private static Item Bin(double? maxSquareMeters)
        => Item.CreateItem(Article.NewArticleContainer(
            new Name("Bin"), maxArea: maxSquareMeters is { } m2 ? Area.FromSquareMeters(m2) : null));

    private void Holds(Item container, double squareMeters, int unknown = 0)
        => itemRepository.GetDirectContentsAreaAsync(container.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ContentsArea(Area.FromSquareMeters(squareMeters), unknown)));

    private static ContentsArea SquareMeters(double squareMeters) => new(Area.FromSquareMeters(squareMeters), 0);

    [Fact]
    public void TheFootprint_IsTheFirstTwoDimensionsMultiplied()
    {
        var article = Article.NewArticle(new Name("Pallet"));
        article.SetMetrics(null, Length.FromMeters(1.2), Length.FromCentimeters(80), Length.FromMeters(2));

        Assert.Equal(0.96, article.Footprint!.Value.SquareMeters, 9);
    }

    [Fact]
    public void TheFootprint_IsUnknown_WhenAFirstDimensionIsMissing()
    {
        var onlyX = Article.NewArticle(new Name("Rod"));
        onlyX.SetMetrics(null, Length.FromMeters(1), null, Length.FromMeters(1));

        Assert.Null(onlyX.Footprint);
        Assert.Null(Article.NewArticle(new Name("Unmeasured")).Footprint);
    }

    [Fact]
    public void AContainer_CanHaveAMaximumArea_ThatMustBePositive()
    {
        var bin = Article.NewArticleContainer(new Name("Bin"), maxArea: Area.FromSquareMeters(2));

        Assert.Equal(Area.FromSquareMeters(2), bin.Container!.MaxArea);
        Assert.Null(Article.NewArticleContainer(new Name("Open")).Container!.MaxArea);
        Assert.Throws<FargoCoreException>(() => Article.NewArticleContainer(new Name("Bad"), maxArea: Area.Zero));
        Assert.Throws<FargoCoreException>(() => Article.NewArticleContainer(new Name("Bad"), maxArea: Area.FromSquareMeters(-1)));
    }

    [Fact]
    public void AMaximumArea_InAnUndefinedUnit_IsRejected()
    {
        Assert.Throws<FargoCoreException>(
            () => Article.NewArticleContainer(new Name("Bad"), maxArea: Area.FromAcres(1)));
    }

    [Fact]
    public async Task WithinTheMaximum_IsAccepted_AndExactlyAtItToo()
    {
        var bin = Bin(2);
        Holds(bin, 1);

        await Service().ValidateAreaCapacityAsync(bin, SquareMeters(0.5));
        await Service().ValidateAreaCapacityAsync(bin, SquareMeters(1));
    }

    [Fact]
    public async Task OverTheMaximum_IsRejectedWithTheContainerAndTheAreas()
    {
        var bin = Bin(2);
        Holds(bin, 1, unknown: 2);

        var exception = await Assert.ThrowsAsync<FargoCoreException>(
            () => Service().ValidateAreaCapacityAsync(bin, SquareMeters(1.5)));

        Assert.Contains(bin.Guid.ToString(), exception.Message);
        Assert.Contains("2 of the items", exception.Message);
        Assert.Equal(FargoErrorType.InvalidOperation, exception.ErrorType);
    }

    [Fact]
    public async Task AContainerWithoutAMaximumArea_IsNotChecked()
    {
        var bin = Bin(null);

        await Service().ValidateAreaCapacityAsync(bin, SquareMeters(1_000_000));

        await itemRepository.DidNotReceiveWithAnyArgs().GetDirectContentsAreaAsync(default);
    }

    [Fact]
    public void AreaOf_MultipliesTheFootprintAndReportsAnUnknownOne()
    {
        var pallet = Article.NewArticle(new Name("Pallet"), ArticleTrackingMode.Event);
        pallet.SetMetrics(null, Length.FromMeters(1), Length.FromMeters(2), null);

        Assert.Equal(5, ItemService.AreaOf(pallet, 2.5).Total.SquareMeters, 9);
        Assert.Equal(0, ItemService.AreaOf(pallet, 2.5).UnknownAreaCount);

        var unknown = ItemService.AreaOf(Article.NewArticle(new Name("Mystery")), 3);
        Assert.Equal(Area.Zero, unknown.Total);
        Assert.Equal(1, unknown.UnknownAreaCount);
    }

    [Fact]
    public void APlacedItem_TakesItsOwnFootprint_AContainerToo()
    {
        var crate = Item.CreateItem(Article.NewArticleContainer(new Name("Crate")));
        crate.Article.SetMetrics(null, Length.FromMeters(1), Length.FromMeters(1), Length.FromMeters(1));

        Assert.Equal(1, ItemService.GetPlacedArea(crate).Total.SquareMeters, 9);
    }

    [Fact]
    public void TheUsage_IsTheUsedAreaOverTheMaximum()
    {
        var usage = new ContainerAreaUsage(Area.FromSquareMeters(1.5), Area.FromSquareCentimeters(20_000));

        Assert.Equal(75, usage.UtilizationPercentage!.Value, 6);
        Assert.Equal(150, new ContainerAreaUsage(Area.FromSquareMeters(3), Area.FromSquareMeters(2)).UtilizationPercentage!.Value, 6);
        Assert.Null(new ContainerAreaUsage(Area.FromSquareMeters(3), null).UtilizationPercentage);
    }
}
