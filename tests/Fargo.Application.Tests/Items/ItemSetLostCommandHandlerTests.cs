using Fargo.Application.Commands.Items;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Tests.Common;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using UnitsNet;

namespace Fargo.Application.Tests.Items;

public class ItemSetLostCommandHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IItemRepository itemRepository = Substitute.For<IItemRepository>();
    private readonly IArticleItemEventRepository itemEventRepository = Substitute.For<IArticleItemEventRepository>();
    private readonly IItemEventRepository itemHistoryRepository = Substitute.For<IItemEventRepository>();
    private readonly TestCurrentActor currentActor = new();
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero));

    private ItemSetLostCommandHandler CreateHandler()
        => new(
            new ItemService(itemRepository),
            ActorTestFactory.Resolver(userRepository),
            itemRepository,
            itemEventRepository,
            itemHistoryRepository,
            currentActor,
            clock);

    private void Allowed() => ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.MarkItemLost]);

    private static Item NewBox(string name = "Box") => Item.CreateItem(Article.NewArticleContainer(new Name(name)));

    private static Item NewTool() => Item.CreateItem(Article.NewArticle(new Name("Tool")));

    private Item Existing(Item item)
    {
        itemRepository.GetByGuidAsync(item.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(item));
        itemRepository.GetContainedDescendantGuidsAsync(item.Guid, false, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([]));

        return item;
    }

    private static Item LostTool(Item from)
    {
        var tool = NewTool();
        tool.PlaceInsideContainer(from);
        tool.MarkLost();

        return tool;
    }

    [Fact]
    public async Task WithoutThePermission_IsDenied()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.MoveItem, ActionType.EditItem]);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemSetLostCommand(Guid.NewGuid(), true)));
    }

    [Fact]
    public async Task AnItemThatDoesNotExist_IsNotFound()
    {
        Allowed();

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemSetLostCommand(Guid.NewGuid(), true)));
    }

    [Fact]
    public async Task MarkingLost_TakesTheItemOutOfItsContainer_AndRecordsTheLoss()
    {
        Allowed();
        var box = NewBox();
        var tool = Existing(NewTool());
        tool.PlaceInsideContainer(box);

        await CreateHandler().HandleAsync(new ItemSetLostCommand(tool.Guid, true));

        Assert.Equal(ItemStatus.Lost, tool.Status);
        Assert.Null(tool.ParentItemContainerGuid);
        itemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e =>
            e.ItemGuid == tool.Guid
            && e.ArticleItemEventType == ArticleItemEventType.Lost
            && e.FromItemContainerGuid == box.Guid
            && e.ToItemContainerGuid == null
            && e.ActorGuid == currentActor.Guid
            && e.OccurredAt == clock.GetUtcNow()));
    }

    [Fact]
    public async Task MarkingAnItemLostThatIsAlreadyLost_DoesNothing()
    {
        Allowed();
        var tool = Existing(LostTool(NewBox()));

        await CreateHandler().HandleAsync(new ItemSetLostCommand(tool.Guid, true));

        itemEventRepository.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task AFixedItem_CannotBeMarkedLost()
    {
        Allowed();
        var tool = Existing(NewTool());
        tool.PlaceInsideContainer(NewBox());
        tool.Fix();

        await Assert.ThrowsAsync<FargoCoreException>(() => CreateHandler().HandleAsync(new ItemSetLostCommand(tool.Guid, true)));

        Assert.Equal(ItemStatus.Active, tool.Status);
        itemEventRepository.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task MarkingFound_PutsTheItemBackInTheContainerItWasLostFrom()
    {
        Allowed();
        var box = Existing(NewBox());
        var tool = Existing(LostTool(box));

        await CreateHandler().HandleAsync(new ItemSetLostCommand(tool.Guid, false));

        Assert.Equal(ItemStatus.Active, tool.Status);
        Assert.Equal(box.Guid, tool.ParentItemContainerGuid);
        itemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e =>
            e.ItemGuid == tool.Guid
            && e.ArticleItemEventType == ArticleItemEventType.Found
            && e.FromItemContainerGuid == null
            && e.ToItemContainerGuid == box.Guid));
    }

    [Fact]
    public async Task MarkingFound_IntoAnotherContainer_UsesIt()
    {
        Allowed();
        var tool = Existing(LostTool(NewBox()));
        var other = Existing(NewBox("Other"));

        await CreateHandler().HandleAsync(new ItemSetLostCommand(tool.Guid, false, other.Guid));

        Assert.Equal(other.Guid, tool.ParentItemContainerGuid);
    }

    [Fact]
    public async Task MarkingFound_WhenTheOldContainerIsGone_LeavesTheItemLoose()
    {
        Allowed();
        var tool = Existing(LostTool(NewBox()));

        await CreateHandler().HandleAsync(new ItemSetLostCommand(tool.Guid, false));

        Assert.Equal(ItemStatus.Active, tool.Status);
        Assert.Null(tool.ParentItemContainerGuid);
        itemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e => e.ArticleItemEventType == ArticleItemEventType.Found && e.ToItemContainerGuid == null));
    }

    [Fact]
    public async Task MarkingFound_WhenTheOldContainerIsLostItself_LeavesTheItemLoose()
    {
        Allowed();
        var box = Existing(NewBox());
        var tool = Existing(LostTool(box));
        box.MarkLost();

        await CreateHandler().HandleAsync(new ItemSetLostCommand(tool.Guid, false));

        Assert.Null(tool.ParentItemContainerGuid);
        Assert.Equal(ItemStatus.Active, tool.Status);
    }

    [Fact]
    public async Task MarkingFound_IntoAContainerThatDoesNotExist_IsNotFound()
    {
        Allowed();
        var tool = Existing(LostTool(NewBox()));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemSetLostCommand(tool.Guid, false, Guid.NewGuid())));

        Assert.Equal(ItemStatus.Lost, tool.Status);
    }

    [Fact]
    public async Task MarkingFound_IntoALostContainer_IsRejected()
    {
        Allowed();
        var tool = Existing(LostTool(NewBox()));
        var lostBox = Existing(NewBox("Lost"));
        lostBox.MarkLost();

        await Assert.ThrowsAsync<FargoCoreException>(
            () => CreateHandler().HandleAsync(new ItemSetLostCommand(tool.Guid, false, lostBox.Guid)));

        itemEventRepository.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task MarkingFoundAnItemThatIsNotLost_DoesNothing()
    {
        Allowed();
        var box = NewBox();
        var tool = Existing(NewTool());
        tool.PlaceInsideContainer(box);

        await CreateHandler().HandleAsync(new ItemSetLostCommand(tool.Guid, false, Existing(NewBox("Other")).Guid));

        Assert.Equal(box.Guid, tool.ParentItemContainerGuid);
        itemEventRepository.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task AFoundItem_IsCheckedAgainstTheAllowList()
    {
        Allowed();
        var allowedArticle = Article.NewArticle(new Name("Only this"));
        var picky = Existing(Item.CreateItem(Article.NewArticleContainer(
            new Name("Picky"), allowedArticles: [(allowedArticle, null)])));
        var tool = Existing(LostTool(NewBox()));

        await Assert.ThrowsAsync<FargoCoreException>(
            () => CreateHandler().HandleAsync(new ItemSetLostCommand(tool.Guid, false, picky.Guid)));

        Assert.Equal(ItemStatus.Lost, tool.Status);
    }

    [Fact]
    public async Task AFoundContainer_CannotBePlacedInsideItsOwnContents()
    {
        Allowed();
        var crate = Existing(NewBox("Crate"));
        crate.MarkLost();
        var inside = Existing(NewBox("Inside"));
        itemRepository.GetContainedDescendantGuidsAsync(crate.Guid, false, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([inside.Guid]));

        await Assert.ThrowsAsync<FargoCoreException>(
            () => CreateHandler().HandleAsync(new ItemSetLostCommand(crate.Guid, false, inside.Guid)));

        await itemRepository.Received(1).AcquireContainmentLockAsync(Arg.Any<CancellationToken>());
        Assert.Equal(ItemStatus.Lost, crate.Status);
    }

    [Fact]
    public async Task AFoundItem_RespectsTheCapacityWhenAsked_AndOnlyThen()
    {
        Allowed();
        var article = Article.NewArticle(new Name("Anvil"));
        article.SetMetrics(Mass.FromKilograms(5), Length.FromMeters(2), Length.FromMeters(2), Length.FromMeters(1));
        var anvil = Existing(Item.CreateItem(article));
        anvil.MarkLost();
        var shelf = Existing(Item.CreateItem(Article.NewArticleContainer(
            new Name("Shelf"), Mass.FromKilograms(10), maxVolume: Volume.FromCubicMeters(5))));
        itemRepository.GetContentsMassAsync(shelf.Guid, true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ContentsMass(Mass.FromKilograms(8), 0)));
        itemRepository.GetDirectContentsVolumeAsync(shelf.Guid, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ContentsVolume(Volume.FromCubicMeters(3), 0)));

        // 5 kg on top of 8 kg is over 10 kg.
        await Assert.ThrowsAsync<FargoCoreException>(() => CreateHandler().HandleAsync(
            new ItemSetLostCommand(anvil.Guid, false, shelf.Guid, EnforceMaxMass: true)));

        // 4 m3 on top of 3 m3 is over 5 m3.
        await Assert.ThrowsAsync<FargoCoreException>(() => CreateHandler().HandleAsync(
            new ItemSetLostCommand(anvil.Guid, false, shelf.Guid, EnforceMaxVolume: true)));

        Assert.Equal(ItemStatus.Lost, anvil.Status);
        await itemRepository.Received(2).AcquireContainerCapacityLockAsync(shelf.Guid, Arg.Any<CancellationToken>());

        // Without the flags nothing is weighed.
        await CreateHandler().HandleAsync(new ItemSetLostCommand(anvil.Guid, false, shelf.Guid));

        Assert.Equal(shelf.Guid, anvil.ParentItemContainerGuid);
    }
}
