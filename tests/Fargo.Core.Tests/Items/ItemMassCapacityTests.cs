using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Informations;
using NSubstitute;
using UnitsNet;

namespace Fargo.Core.Tests.Items;

public class ItemMassCapacityTests
{
    private readonly IItemRepository itemRepository = Substitute.For<IItemRepository>();

    private ItemService Service() => new(itemRepository);

    private static Item Bin(double? maxKilograms)
        => Item.CreateItem(Article.NewArticleContainer(
            new Name("Bin"), maxKilograms is { } kg ? Mass.FromKilograms(kg) : null));

    private void Holds(Item container, double kilograms, int unknown = 0)
        => itemRepository.GetContentsMassAsync(container.Guid, true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ContentsMass(Mass.FromKilograms(kilograms), unknown)));

    private static ContentsMass Kilograms(double kilograms) => new(Mass.FromKilograms(kilograms), 0);

    [Fact]
    public async Task WithinTheMaximum_IsAccepted_AndExactlyAtItToo()
    {
        var bin = Bin(10);
        Holds(bin, 6);

        await Service().ValidateMassCapacityAsync(bin, Kilograms(3));

        await Service().ValidateMassCapacityAsync(bin, Kilograms(4));
    }

    [Fact]
    public async Task OverTheMaximum_IsRejectedWithTheContainerAndTheMasses()
    {
        var bin = Bin(10);
        Holds(bin, 6, unknown: 2);

        var exception = await Assert.ThrowsAnyAsync<FargoCoreException>(
            () => Service().ValidateMassCapacityAsync(bin, Kilograms(4.5)));

        Assert.Contains(bin.Guid.ToString(), exception.Message);
        Assert.Contains("10", exception.Message);
        Assert.Contains("2 of the items", exception.Message);
    }

    [Fact]
    public async Task AContainerWithoutMaximumMass_IsNotChecked()
    {
        var bin = Bin(null);

        await Service().ValidateMassCapacityAsync(bin, Kilograms(1_000_000));

        await itemRepository.DidNotReceiveWithAnyArgs().GetContentsMassAsync(default, default);
    }

    [Fact]
    public void MassOf_MultipliesTheUnitMassAndReportsUnknownMass()
    {
        var sand = Article.NewArticle(new Name("Sand"), ArticleTrackingMode.Event);
        sand.SetMetrics(Mass.FromKilograms(2), null, null, null);

        Assert.Equal(Mass.FromKilograms(5), ItemService.MassOf(sand, 2.5).Total);
        Assert.Equal(0, ItemService.MassOf(sand, 2.5).UnknownMassCount);

        var unknown = ItemService.MassOf(Article.NewArticle(new Name("Mystery")), 3);
        Assert.Equal(Mass.Zero, unknown.Total);
        Assert.Equal(1, unknown.UnknownMassCount);
    }

    [Fact]
    public async Task APlacedContainer_WeighsItselfAndEverythingInside()
    {
        var crate = Item.CreateItem(Article.NewArticleContainer(new Name("Crate")));
        crate.Article.SetMetrics(Mass.FromKilograms(1), null, null, null);
        itemRepository.GetContentsMassAsync(crate.Guid, true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Kilograms(7)));

        var placed = await Service().GetPlacedMassAsync(crate);

        Assert.Equal(Mass.FromKilograms(8), placed.Total);
    }

    [Fact]
    public async Task APlacedLeafItem_WeighsOnlyItself()
    {
        var tool = Article.NewArticle(new Name("Tool"));
        tool.SetMetrics(Mass.FromGrams(300), null, null, null);

        var placed = await Service().GetPlacedMassAsync(Item.CreateItem(tool));

        Assert.Equal(Mass.FromGrams(300), placed.Total);
        await itemRepository.DidNotReceiveWithAnyArgs().GetContentsMassAsync(default, default);
    }
}
