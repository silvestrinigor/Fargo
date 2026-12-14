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
    private readonly IArticleItemEventRepository itemEventRepository = Substitute.For<IArticleItemEventRepository>();
    private readonly IItemEventRepository itemHistoryRepository = Substitute.For<IItemEventRepository>();
    private readonly TestCurrentActor currentActor = new();
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero));

    private ItemSetLostCommandHandler CreateHandler()
        => new(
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
        itemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e =>
            e.ItemGuid == tool.Guid
            && e.ArticleItemEventType == ArticleItemEventType.Lost
            && e.FromItemContainerGuid == box.Guid
            && e.ToItemContainerGuid == null
            && e.ActorGuid == currentActor.Guid
            && e.OccurredAt == clock.GetUtcNow()));
        itemHistoryRepository.Received(1).Add(Arg.Is<ItemEvent>(e =>
            e.ItemEventType == ItemEventType.Lost && e.FromItemContainerGuid == box.Guid));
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
        itemEventRepository.Received(1).Add(Arg.Is<ArticleItemEvent>(e =>
            e.ItemGuid == tool.Guid
            && e.ArticleItemEventType == ArticleItemEventType.Found
            && e.FromItemContainerGuid == null
            && e.ToItemContainerGuid == box.Guid));
    }

    [Fact]
    public async Task MarkingFoundAnItemThatIsNotLost_DoesNothing()
    {
        Allowed();
        var tool = Existing(ToolIn(NewBox()));

        await CreateHandler().HandleAsync(new ItemSetLostCommand(tool.Guid, false));

        itemEventRepository.DidNotReceiveWithAnyArgs().Add(default!);
    }
}
