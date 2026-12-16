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

public class ItemSetFixedCommandHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IItemRepository itemRepository = Substitute.For<IItemRepository>();
    private readonly IItemEventRepository itemHistoryRepository = Substitute.For<IItemEventRepository>();
    private readonly TestCurrentActor currentActor = new();
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero));

    private ItemSetFixedCommandHandler CreateHandler()
        => new(
            ActorTestFactory.Resolver(userRepository),
            itemRepository,
            itemHistoryRepository,
            currentActor,
            clock);

    private void Allowed() => ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.FixItem]);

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
            () => CreateHandler().HandleAsync(new ItemSetFixedCommand(Guid.NewGuid(), true)));
    }

    [Fact]
    public async Task AnItemThatDoesNotExist_IsNotFound()
    {
        Allowed();

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(
            () => CreateHandler().HandleAsync(new ItemSetFixedCommand(Guid.NewGuid(), true)));
    }

    [Fact]
    public async Task Fixing_KeepsTheItemWhereItIs_AndRecordsTheEvent()
    {
        Allowed();
        var box = NewBox();
        var tool = Existing(ToolIn(box));

        await CreateHandler().HandleAsync(new ItemSetFixedCommand(tool.Guid, true));

        Assert.True(tool.IsFixed);
        Assert.Equal(box.Guid, tool.ParentItemContainerGuid);
        itemHistoryRepository.Received(1).Add(Arg.Is<ItemEvent>(e => e != null &&
            e.ItemGuid == tool.Guid
            && e.ItemEventType == ItemEventType.Fixed
            && e.ActorGuid == currentActor.Guid
            && e.OccurredAt == clock.GetUtcNow()));
    }

    [Fact]
    public async Task FixingAnItemThatIsAlreadyFixed_DoesNothing()
    {
        Allowed();
        var tool = Existing(ToolIn(NewBox()));
        tool.Fix();

        await CreateHandler().HandleAsync(new ItemSetFixedCommand(tool.Guid, true));

        itemHistoryRepository.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task Unfixing_ReleasesTheItem_AndRecordsTheEvent()
    {
        Allowed();
        var tool = Existing(ToolIn(NewBox()));
        tool.Fix();

        await CreateHandler().HandleAsync(new ItemSetFixedCommand(tool.Guid, false));

        Assert.False(tool.IsFixed);
        itemHistoryRepository.Received(1).Add(Arg.Is<ItemEvent>(e => e != null &&
            e.ItemGuid == tool.Guid && e.ItemEventType == ItemEventType.Unfixed));
    }

    [Fact]
    public async Task UnfixingAnItemThatIsNotFixed_DoesNothing()
    {
        Allowed();
        var tool = Existing(ToolIn(NewBox()));

        await CreateHandler().HandleAsync(new ItemSetFixedCommand(tool.Guid, false));

        itemHistoryRepository.DidNotReceiveWithAnyArgs().Add(default!);
    }
}
