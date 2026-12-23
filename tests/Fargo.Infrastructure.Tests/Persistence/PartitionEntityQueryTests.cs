using Fargo.Application.Common.Paging;
using Fargo.Core.Common;
using Fargo.Core.Entities;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Entities.SupplyOrders;
using Fargo.Core.Entities.UserGroups;
using Fargo.Core.Identity.Credentials;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The entities of every kind placed in a partition, listed as one sequence. The tests place their entities in the
/// global partition and list it.
/// </summary>
public class PartitionEntityQueryTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private static readonly Pagination Everything = new(new Page(1), new Limit(Limit.MaxValue));

    private static readonly IReadOnlySet<ActorType> BothActors = new HashSet<ActorType> { ActorType.User, ActorType.Service };

    private static readonly IReadOnlySet<EntityType> AllKinds = new HashSet<EntityType>
    {
        EntityType.Article, EntityType.Item, EntityType.Actor, EntityType.UserGroup, EntityType.SupplyOrder
    };

    public async Task InitializeAsync()
    {
        await using var context = postgres.CreateContext();

        if (!await context.Partitions.AnyAsync(p => p.Guid == FargoCoreWellKnowGuids.GlobalPartitionGuid))
        {
            context.Partitions.Add(Partition.CreateGlobalPartition(new Name("global")));

            await context.SaveChangesAsync();
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ShouldListTheEntitiesOfEveryKindFoundByTheSearch()
    {
        var seeded = await SeedAsync();

        var page = await ListAsync(AllKinds, BothActors, search: seeded.Token);

        Assert.Equal(5, page.TotalCount);
        Assert.Equal(
            [
                (seeded.Article, EntityType.Article),
                (seeded.User, EntityType.Actor),
                (seeded.ServiceAccount, EntityType.Actor),
                (seeded.UserGroup, EntityType.UserGroup),
                (seeded.SupplyOrder, EntityType.SupplyOrder)
            ],
            page.Items.Select(e => (e.Guid, e.EntityType)).OrderBy(e => Array.IndexOf(seeded.InOrder, e.Guid)));
    }
    [Fact]
    public async Task ShouldOrderByTheNameOfEachEntity()
    {
        var seeded = await SeedAsync();

        var page = await ListAsync(AllKinds, BothActors, search: seeded.Token);

        // The names end in a, b, c, d and e after the token, so by name they come in that order.
        Assert.Equal(
            seeded.InOrder,
            page.Items.Select(e => e.Guid));
    }

    [Fact]
    public async Task ShouldListOnlyTheRequestedKinds()
    {
        var seeded = await SeedAsync();

        var page = await ListAsync(new HashSet<EntityType> { EntityType.UserGroup }, BothActors, search: seeded.Token);

        Assert.Equal(seeded.UserGroup, Assert.Single(page.Items).Guid);
    }

    [Fact]
    public async Task ShouldListOnlyTheRequestedKindsOfActor()
    {
        var seeded = await SeedAsync();

        var users = await ListAsync(
            new HashSet<EntityType> { EntityType.Actor }, new HashSet<ActorType> { ActorType.User }, search: seeded.Token);
        var services = await ListAsync(
            new HashSet<EntityType> { EntityType.Actor }, new HashSet<ActorType> { ActorType.Service }, search: seeded.Token);

        Assert.Equal(seeded.User, Assert.Single(users.Items).Guid);
        Assert.Equal(seeded.ServiceAccount, Assert.Single(services.Items).Guid);
    }

    [Fact]
    public async Task ShouldListNothingForNoKinds()
    {
        var page = await ListAsync(new HashSet<EntityType>(), BothActors);

        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalCount);
    }

    [Fact]
    public async Task ShouldListNothingForAnActorWhenNoKindOfActorIsReadable()
    {
        await SeedAsync();

        var page = await ListAsync(new HashSet<EntityType> { EntityType.Actor }, new HashSet<ActorType>());

        Assert.Empty(page.Items);
    }

    [Fact]
    public async Task ShouldListNothingForAPartitionWithoutEntities()
    {
        await SeedAsync();

        await using var context = postgres.CreateContext();

        var page = await new PartitionEntityRepository(context).GetManyInfoAsync(
            [Guid.NewGuid()], AllKinds, BothActors, Everything);

        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalCount);
    }

    [Fact]
    public async Task ShouldPageWithoutRepeatingOrSkippingAnEntity()
    {
        var seeded = await SeedAsync();

        var first = await ListAsync(AllKinds, BothActors, new Pagination(new Page(1), new Limit(2)), seeded.Token);
        var second = await ListAsync(AllKinds, BothActors, new Pagination(new Page(2), new Limit(2)), seeded.Token);
        var third = await ListAsync(AllKinds, BothActors, new Pagination(new Page(3), new Limit(2)), seeded.Token);

        Assert.Equal(5, first.TotalCount);
        Assert.Equal(
            seeded.InOrder,
            first.Items.Concat(second.Items).Concat(third.Items).Select(e => e.Guid));
    }

    [Fact]
    public async Task ShouldOrderByTypeWhenAsked()
    {
        var seeded = await SeedAsync();

        var page = await ListAsync(AllKinds, BothActors, search: seeded.Token, sort: new Sort("type", SortDirection.Descending));

        Assert.Equal(EntityType.SupplyOrder, page.Items.First().EntityType);
        Assert.Equal(EntityType.Article, page.Items.Last().EntityType);
    }

    [Fact]
    public async Task ShouldRejectASortFieldThatIsNotListed()
    {
        await Assert.ThrowsAsync<Fargo.Application.Common.Exceptions.InvalidSortFieldFargoApplicationException>(
            () => ListAsync(AllKinds, BothActors, sort: new Sort("description", SortDirection.Ascending)));
    }

    [Fact]
    public async Task ShouldListAnActiveItemAndHideALostOne()
    {
        var article = Article.NewArticle(new Name($"Thing {Guid.NewGuid()}"));
        var active = Item.CreateItem(article);
        var lost = Item.CreateItem(article);

        await using (var context = postgres.CreateContext())
        {
            var global = await context.Partitions.SingleAsync(p => p.Guid == FargoCoreWellKnowGuids.GlobalPartitionGuid);

            active.AddPartition(global);
            lost.AddPartition(global);

            context.Items.AddRange(active, lost);

            await context.SaveChangesAsync();
        }

        await using (var context = postgres.CreateContext())
        {
            var loaded = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == lost.Guid);

            loaded.MarkLost();

            await context.SaveChangesAsync();
        }

        var page = await ListAsync(new HashSet<EntityType> { EntityType.Item }, BothActors);

        Assert.Contains(page.Items, e => e.Guid == active.Guid && e.EntityType == EntityType.Item);
        Assert.DoesNotContain(page.Items, e => e.Guid == lost.Guid);
    }

    private async Task<Application.Common.Paging.PagedResult<Application.Dtos.Partitions.PartitionEntityDto>> ListAsync(
        IReadOnlySet<EntityType> types,
        IReadOnlySet<ActorType> actorTypes,
        Pagination? pagination = null,
        string? search = null,
        Sort? sort = null)
    {
        await using var context = postgres.CreateContext();

        return await new PartitionEntityRepository(context).GetManyInfoAsync(
            [FargoCoreWellKnowGuids.GlobalPartitionGuid],
            types,
            actorTypes,
            pagination ?? Everything,
            sort,
            search);
    }

    // Whether the token reaches each kind through the search of that kind: the name of an article, the nameid of a
    // user, a service account and a group, and the reference of a supply order.
    private async Task<Seeded> SeedAsync()
    {
        var token = $"q{Guid.NewGuid():N}"[..12];

        var article = Article.NewArticle(new Name($"{token}a"));
        var user = Actor.NewUser(new Nameid($"{token}b"));
        var serviceAccount = Actor.NewServiceAccount(new Nameid($"{token}c"), new PasswordHash("hash"));
        var group = UserGroup.CreateUserGroup(new Nameid($"{token}d"));
        var order = SupplyOrder.NewSupplyOrder(new Name($"{token}e"), DateTimeOffset.UtcNow);

        await using var context = postgres.CreateContext();

        var global = await context.Partitions.SingleAsync(p => p.Guid == FargoCoreWellKnowGuids.GlobalPartitionGuid);

        article.AddPartition(global);
        user.AddPartition(global);
        serviceAccount.AddPartition(global);
        group.AddPartition(global);
        order.AddPartition(global);

        context.Articles.Add(article);
        context.Actors.AddRange(user, serviceAccount);
        context.UserGroups.Add(group);
        context.SupplyOrders.Add(order);

        await context.SaveChangesAsync();

        return new Seeded(token, article.Guid, user.Guid, serviceAccount.Guid, group.Guid, order.Guid);
    }

    private sealed record Seeded(string Token, Guid Article, Guid User, Guid ServiceAccount, Guid UserGroup, Guid SupplyOrder)
    {
        public Guid[] InOrder => [Article, User, ServiceAccount, UserGroup, SupplyOrder];
    }
}
