using Fargo.Application.Commands.Items;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Tests.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Fargo.Application.Tests.Items;

public class ItemSetLostCommandHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IItemRepository itemRepository = Substitute.For<IItemRepository>();
    private readonly IItemEventRepository itemEventRepository = Substitute.For<IItemEventRepository>();
    private readonly IStockEventRepository stockEventRepository = Substitute.For<IStockEventRepository>();
    private readonly TestCurrentActor currentActor = new();
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero));

    private ItemSetLostCommandHandler CreateHandler()
        => new(
            ActorTestFactory.Resolver(userRepository),
            itemRepository,
            itemEventRepository,
            stockEventRepository,
            currentActor,
            clock);

    private void Allowed() => ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.MarkItemLost]);

    private static Item NewBox(string name = "Box") => Item.CreateItem(Article.NewArticleContainer(new Name(name)));

    private static Item NewTool() => Item.CreateItem(Article.NewArticle(new Name("Tool")));

    private Item Existing(Item item)
    {
        itemRepository.GetByGuidAsync(item.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(item));

        return item;
    }

    private static Item ToolIn(Item box)
    {
        var tool = NewTool();
        tool.PlaceInsideContainer(box);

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
    public async Task MarkingLost_KeepsTheItemInItsContainer_AndRecordsTheLoss()
    {
        Allowed();
        var box = NewBox();
        var tool = Existing(ToolIn(box));

        await CreateHandler().HandleAsync(new ItemSetLostCommand(tool.Guid, true));

        Assert.Equal(ItemStatus.Lost, tool.Status);
        Assert.Equal(box.Guid, tool.ParentItemContainerGuid);
        var lost = Assert.Single(itemEventRepository.AddedEvents());
        Assert.Equal(ItemEventType.Lost, lost.ItemEventType);
        Assert.Equal(tool.Guid, lost.ItemGuid);
        Assert.Equal(box.Guid, lost.FromItemContainerGuid);
        Assert.Equal(currentActor.Guid, lost.ActorGuid);
        Assert.Equal(clock.GetUtcNow(), lost.OccurredAt);

        var stockLost = Assert.Single(stockEventRepository.AddedEvents());
        Assert.Equal(StockEventType.StockLost, stockLost.StockEventType);
        Assert.Equal(box.Guid, stockLost.ContainerGuid);
        Assert.Equal(tool.ArticleGuid, stockLost.ArticleGuid);
        Assert.Equal(StockEffect.Decrease, stockLost.StockEffect);
        Assert.NotNull(lost.CorrelationGuid);
        Assert.Equal(lost.CorrelationGuid, stockLost.CorrelationGuid);
    }

    [Fact]
    public async Task MarkingLost_IsAllowedForAFixedItem()
    {
        Allowed();
        var tool = Existing(ToolIn(NewBox()));
        tool.Fix();

        await CreateHandler().HandleAsync(new ItemSetLostCommand(tool.Guid, true));

        Assert.Equal(ItemStatus.Lost, tool.Status);
    }

    [Fact]
    public async Task MarkingAnItemLostThatIsAlreadyLost_DoesNothing()
    {
        Allowed();
        var tool = Existing(ToolIn(NewBox()));
        tool.MarkLost();

        await CreateHandler().HandleAsync(new ItemSetLostCommand(tool.Guid, true));

        itemEventRepository.DidNotReceiveWithAnyArgs().Add(default!);
        stockEventRepository.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task MarkingFound_KeepsTheItemWhereItIs_AndRecordsIt()
    {
        Allowed();
        var box = NewBox();
        var tool = Existing(ToolIn(box));
        tool.MarkLost();

        await CreateHandler().HandleAsync(new ItemSetLostCommand(tool.Guid, false));

        Assert.Equal(ItemStatus.Active, tool.Status);
        Assert.Equal(box.Guid, tool.ParentItemContainerGuid);
        var found = Assert.Single(itemEventRepository.AddedEvents());
        Assert.Equal(ItemEventType.Found, found.ItemEventType);
        Assert.Equal(tool.Guid, found.ItemGuid);
        Assert.Equal(box.Guid, found.ToItemContainerGuid);

        var stockFound = Assert.Single(stockEventRepository.AddedEvents());
        Assert.Equal(StockEventType.StockFound, stockFound.StockEventType);
        Assert.Equal(box.Guid, stockFound.ContainerGuid);
        Assert.Equal(StockEffect.Increase, stockFound.StockEffect);
        Assert.NotNull(found.CorrelationGuid);
        Assert.Equal(found.CorrelationGuid, stockFound.CorrelationGuid);
    }

    [Fact]
    public async Task MarkingFoundAnItemThatIsNotLost_DoesNothing()
    {
        Allowed();
        var tool = Existing(ToolIn(NewBox()));

        await CreateHandler().HandleAsync(new ItemSetLostCommand(tool.Guid, false));

        itemEventRepository.DidNotReceiveWithAnyArgs().Add(default!);
        stockEventRepository.DidNotReceiveWithAnyArgs().Add(default!);
    }
}
