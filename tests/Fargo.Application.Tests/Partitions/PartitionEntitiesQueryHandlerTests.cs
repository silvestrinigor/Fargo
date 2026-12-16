using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Partitions;
using Fargo.Application.Persistence.Repositories;
using Fargo.Application.Queries.Partitions;
using Fargo.Application.Tests.Common;
using Fargo.Core.Entities;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using NSubstitute;

namespace Fargo.Application.Tests.Partitions;

public class PartitionEntitiesQueryHandlerTests
{
    private static readonly Guid PartitionGuid = Guid.NewGuid();

    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IPartitionEntityQueryRepository repository = Substitute.For<IPartitionEntityQueryRepository>();
    private readonly TestCurrentActor currentActor = new();

    private PartitionEntitiesQueryHandler CreateHandler()
        => new(ActorTestFactory.Resolver(userRepository), repository, currentActor);

    [Fact]
    public async Task HandleAsync_WhenReadPartitionIsMissing_ShouldThrowAndNotQuery()
    {
        ActorTestFactory.ConfigureUserActor(
            userRepository, currentActor.Guid, permissions: [ActionType.ReadArticle], partitionAccesses: [PartitionGuid]);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(new PartitionEntitiesQuery(PartitionGuid, new Pagination())));

        await DidNotQueryAsync();
    }

    [Fact]
    public async Task HandleAsync_WhenTheActorHasNoAccessToThePartition_ShouldReturnNullAndNotQuery()
    {
        ActorTestFactory.ConfigureUserActor(
            userRepository,
            currentActor.Guid,
            permissions: [ActionType.ReadPartition, ActionType.ReadArticle],
            partitionAccesses: [Guid.NewGuid()]);

        var result = await CreateHandler().HandleAsync(new PartitionEntitiesQuery(PartitionGuid, new Pagination()));

        Assert.Null(result);
        await DidNotQueryAsync();
    }

    [Fact]
    public async Task HandleAsync_ShouldListOnlyTheKindsTheActorMayRead()
    {
        ConfigureActor(ActionType.ReadArticle, ActionType.ReadUserGroup);

        await CreateHandler().HandleAsync(new PartitionEntitiesQuery(PartitionGuid, new Pagination()));

        await repository.Received(1).GetManyInfoAsync(
            PartitionGuid,
            Arg.Is<IReadOnlySet<EntityType>>(t => t != null && t.SetEquals(new[] { EntityType.Article, EntityType.UserGroup })),
            Arg.Is<IReadOnlySet<ActorType>>(a => a != null && a.Count == 0),
            Arg.Any<Pagination>(),
            Arg.Any<Sort?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(ActionType.ReadUser, ActorType.User)]
    [InlineData(ActionType.ReadServiceAccount, ActorType.Service)]
    public async Task HandleAsync_ShouldListAnActorKindOnlyWhenItsOwnPermissionIsHeld(ActionType permission, ActorType expected)
    {
        ConfigureActor(permission);

        await CreateHandler().HandleAsync(new PartitionEntitiesQuery(PartitionGuid, new Pagination()));

        await repository.Received(1).GetManyInfoAsync(
            PartitionGuid,
            Arg.Is<IReadOnlySet<EntityType>>(t => t != null && t.SetEquals(new[] { EntityType.Actor })),
            Arg.Is<IReadOnlySet<ActorType>>(a => a != null && a.SetEquals(new[] { expected })),
            Arg.Any<Pagination>(),
            Arg.Any<Sort?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenKindsAreRequested_ShouldNarrowThemAndNeverAddOneTheActorMayNotRead()
    {
        ConfigureActor(ActionType.ReadArticle, ActionType.ReadItem);

        await CreateHandler().HandleAsync(new PartitionEntitiesQuery(
            PartitionGuid, new Pagination(), Types: [EntityType.Item, EntityType.UserGroup, EntityType.Partition]));

        await repository.Received(1).GetManyInfoAsync(
            PartitionGuid,
            Arg.Is<IReadOnlySet<EntityType>>(t => t != null && t.SetEquals(new[] { EntityType.Item })),
            Arg.Any<IReadOnlySet<ActorType>>(),
            Arg.Any<Pagination>(),
            Arg.Any<Sort?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_ShouldForwardTheSortSearchAndPagination()
    {
        ConfigureActor(ActionType.ReadArticle);

        var pagination = new Pagination(new Page(2), new Limit(10));
        var sort = new Sort("type", SortDirection.Descending);

        await CreateHandler().HandleAsync(new PartitionEntitiesQuery(PartitionGuid, pagination, Sort: sort, Search: "bolt"));

        await repository.Received(1).GetManyInfoAsync(
            PartitionGuid,
            Arg.Any<IReadOnlySet<EntityType>>(),
            Arg.Any<IReadOnlySet<ActorType>>(),
            pagination,
            sort,
            "bolt",
            Arg.Any<CancellationToken>());
    }

    private void ConfigureActor(params ActionType[] permissions)
    {
        ActorTestFactory.ConfigureUserActor(
            userRepository,
            currentActor.Guid,
            permissions: [ActionType.ReadPartition, .. permissions],
            partitionAccesses: [PartitionGuid]);

        repository.GetManyInfoAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlySet<EntityType>>(),
                Arg.Any<IReadOnlySet<ActorType>>(),
                Arg.Any<Pagination>(),
                Arg.Any<Sort?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new PagedResult<PartitionEntityDto>([], 0, 1, 10)));
    }

    private Task DidNotQueryAsync()
        => repository.DidNotReceiveWithAnyArgs().GetManyInfoAsync(default, default!, default!, default!);
}
