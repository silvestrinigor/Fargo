using Fargo.Application.Commands.Items;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Tests.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Informations;
using NSubstitute;

namespace Fargo.Application.Tests.Items;

public class ItemUpdateCommandHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IItemRepository itemRepository = Substitute.For<IItemRepository>();
    private readonly TestCurrentActor currentActor = new();

    private ItemUpdateCommandHandler CreateHandler()
        => new(ActorTestFactory.Resolver(userRepository), itemRepository, currentActor);

    private void Allowed() => ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.EditItem]);

    private Item Existing(Item item)
    {
        itemRepository.GetByGuidAsync(item.Guid, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(item));

        return item;
    }

    private static Item NewTool() => Item.CreateItem(Article.NewArticle(new Name("Tool")));

    [Fact]
    public async Task Update_ShouldSetNameAndDescription()
    {
        Allowed();
        var item = Existing(NewTool());

        await CreateHandler().HandleAsync(new ItemUpdateCommand(
            item.Guid, new ItemUpdateDto("Front desk printer", new Description("On loan"))));

        Assert.Equal("Front desk printer", item.Name?.Value);
        Assert.Equal("On loan", item.Description.Value);
    }

    [Fact]
    public async Task Update_WithNullFields_ShouldLeaveValuesUnchanged()
    {
        Allowed();
        var item = Existing(NewTool());
        item.SetName("Original");
        item.SetDescription(new Description("Original note"));

        await CreateHandler().HandleAsync(new ItemUpdateCommand(item.Guid, new ItemUpdateDto()));

        Assert.Equal("Original", item.Name?.Value);
        Assert.Equal("Original note", item.Description.Value);
    }

    [Fact]
    public async Task Update_WithEmptyName_ShouldClearIt()
    {
        Allowed();
        var item = Existing(NewTool());
        item.SetName("Original");

        await CreateHandler().HandleAsync(new ItemUpdateCommand(item.Guid, new ItemUpdateDto(Name: string.Empty)));

        Assert.Null(item.Name);
    }

    [Fact]
    public async Task Update_WhenPermissionDenied_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: []);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(() => CreateHandler().HandleAsync(
            new ItemUpdateCommand(Guid.NewGuid(), new ItemUpdateDto("x"))));
    }

    [Fact]
    public async Task Update_WhenItemNotFound_ShouldThrow()
    {
        Allowed();
        itemRepository.GetByGuidAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult<Item?>(null));

        await Assert.ThrowsAsync<EntityNotFoundFargoApplicationException>(() => CreateHandler().HandleAsync(
            new ItemUpdateCommand(Guid.NewGuid(), new ItemUpdateDto("x"))));
    }
}
