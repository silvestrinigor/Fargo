using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Persistence.Repositories;
using Fargo.Application.Queries.Articles;
using Fargo.Application.Queries.Items;
using Fargo.Application.Queries.Partitions;
using Fargo.Application.Queries.UserGroups;
using Fargo.Application.Queries.Users;
using Fargo.Application.Tests.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Entities.Items;
using NSubstitute;

namespace Fargo.Application.Tests.Common;

/// <summary>
/// Reading an entity needs its own read permission on top of access to its partitions.
/// </summary>
public class ReadPermissionTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly TestCurrentActor currentActor = new();

    private static readonly Pagination FirstPage = new();

    public static TheoryData<string, ActionType> Queries => new()
    {
        { "article", ActionType.ReadArticle },
        { "article-by-external-id", ActionType.ReadArticle },
        { "article-inventory", ActionType.ReadArticle },
        { "articles", ActionType.ReadArticle },
        { "item", ActionType.ReadItem },
        { "items", ActionType.ReadItem },
        { "item-location", ActionType.ReadItem },
        { "item-moviments", ActionType.ReadItem },
        { "container-inventory", ActionType.ReadItem },
        { "user", ActionType.ReadUser },
        { "users", ActionType.ReadUser },
        { "user-group", ActionType.ReadUserGroup },
        { "user-groups", ActionType.ReadUserGroup },
        { "partition", ActionType.ReadPartition },
        { "partitions", ActionType.ReadPartition },
    };

    private Task Run(string query)
    {
        var resolver = ActorTestFactory.Resolver(userRepository);
        var articles = Substitute.For<IArticleQueryRepository>();
        var items = Substitute.For<IItemQueryRepository>();
        var itemEntities = Substitute.For<IItemRepository>();
        var users = Substitute.For<IUserQueryRepository>();
        var groups = Substitute.For<IUserGroupQueryRepository>();
        var partitions = Substitute.For<IPartitionQueryRepository>();
        var guid = Guid.NewGuid();

        return query switch
        {
            "article" => new ArticleQueryHandler(resolver, articles, currentActor)
                .HandleAsync(new ArticleByGuidQuery(guid)),
            "article-by-external-id" => new ArticleQueryHandler(resolver, articles, currentActor)
                .HandleAsync(new ArticleByExternalIdQuery(new Fargo.Core.Informations.ExternalId("1"))),
            "article-inventory" => new ArticleInventoryQueryHandler(resolver, articles, Substitute.For<IItemStockHistoryRepository>(), currentActor)
                .HandleAsync(new ArticleInventoryByGuidQuery(guid)),
            "articles" => new ArticlesQueryHandler(resolver, articles, currentActor)
                .HandleAsync(new ArticlesQuery(FirstPage)),
            "item" => new ItemSingleQueryHandler(resolver, items, currentActor)
                .HandleAsync(new ItemSingleQuery(guid)),
            "items" => new ItemsQueryHandler(resolver, items, currentActor)
                .HandleAsync(new ItemsQuery(FirstPage)),
            "item-location" => new ItemLocationQueryHandler(resolver, items, currentActor)
                .HandleAsync(new ItemLocationQuery(guid)),
            "item-moviments" => new ItemMovimentsQueryHandler(resolver, items, currentActor)
                .HandleAsync(new ItemMovimentsQuery(guid)),
            "container-inventory" => new ItemContainerInventoryQueryHandler(resolver, items, itemEntities, Substitute.For<IItemStockHistoryRepository>(), currentActor)
                .HandleAsync(new ItemContainerInventoryByGuidQuery(guid)),
            "user" => new UserSingleQueryHandler(resolver, users, currentActor)
                .HandleAsync(new UserSingleQuery(guid)),
            "users" => new UsersQueryHandler(resolver, users, currentActor)
                .HandleAsync(new UsersQuery(FirstPage)),
            "user-group" => new UserGroupSingleQueryHandler(resolver, groups, currentActor)
                .HandleAsync(new UserGroupSingleQuery(guid)),
            "user-groups" => new UserGroupsQueryHandler(resolver, groups, currentActor)
                .HandleAsync(new UserGroupsQuery(FirstPage)),
            "partition" => new PartitionSingleQueryHandler(resolver, partitions, currentActor)
                .HandleAsync(new PartitionSingleQuery(guid)),
            "partitions" => new PartitionsQueryHandler(resolver, partitions, currentActor)
                .HandleAsync(new PartitionsQuery(FirstPage)),
            _ => throw new ArgumentOutOfRangeException(nameof(query)),
        };
    }

    [Theory]
    [MemberData(nameof(Queries))]
    public async Task Query_WithoutItsReadPermission_IsDenied(string query, ActionType _)
    {
        // Every other permission, including the edit permissions, is not enough.
        ActorTestFactory.ConfigureUserActor(
            userRepository,
            currentActor.Guid,
            [.. Enum.GetValues<ActionType>().Where(a => a is not (
                ActionType.ReadArticle or ActionType.ReadItem or ActionType.ReadUser
                or ActionType.ReadUserGroup or ActionType.ReadPartition))]);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(() => Run(query));
    }

    [Theory]
    [MemberData(nameof(Queries))]
    public async Task Query_WithItsReadPermission_IsAllowed(string query, ActionType permission)
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [permission]);

        await Run(query);
    }

    [Fact]
    public async Task ReadingYourOwnProfile_NeedsNoReadPermission()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: []);
        var handler = new UserSingleQueryHandler(
            ActorTestFactory.Resolver(userRepository), Substitute.For<IUserQueryRepository>(), currentActor);

        await handler.HandleAsync(new UserSingleQuery(currentActor.Guid));
    }

    [Fact]
    public async Task ReadingAnotherUser_NeedsTheReadPermission()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: []);
        var handler = new UserSingleQueryHandler(
            ActorTestFactory.Resolver(userRepository), Substitute.For<IUserQueryRepository>(), currentActor);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => handler.HandleAsync(new UserSingleQuery(Guid.NewGuid())));
    }
}
