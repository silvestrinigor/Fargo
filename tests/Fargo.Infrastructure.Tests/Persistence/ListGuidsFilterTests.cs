using Fargo.Application.Common.Paging;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Entities.SupplyOrders;
using Fargo.Core.Entities.UserGroups;
using Fargo.Core.Identity.Credentials;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// Every list can be restricted to some guids: null and an empty collection apply no filter,
/// because the API binds a missing query parameter to an empty array.
/// </summary>
public class ListGuidsFilterTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static readonly Pagination Everything = new(new Page(1), new Limit(Limit.MaxValue));

    [Fact]
    public async Task Articles_ShouldMatchOnlyTheGuids()
    {
        var wanted = Article.NewArticle(new Name($"Wanted {Guid.NewGuid()}"));
        var other = Article.NewArticle(new Name($"Other {Guid.NewGuid()}"));

        await SaveAsync(context => context.Articles.AddRange(wanted, other));

        await AssertFilterAsync(wanted.Guid, other.Guid, async (context, guids) =>
            (await new ArticleRepository(context).GetManyInfoOrderedByGuidAsync(Everything, guids: guids))
                .Items.Select(a => a.Guid));
    }

    [Fact]
    public async Task Items_ShouldMatchOnlyTheGuids()
    {
        var article = Article.NewArticle(new Name($"Thing {Guid.NewGuid()}"));
        var wanted = Item.CreateItem(article);
        var other = Item.CreateItem(article);

        await SaveAsync(context => context.Items.AddRange(wanted, other));

        await AssertFilterAsync(wanted.Guid, other.Guid, async (context, guids) =>
            (await new ItemRepository(context).GetManyInfoOrderedByGuidAsync(Everything, guids: guids))
                .Items.Select(i => i.Guid));
    }

    [Fact]
    public async Task Users_ShouldMatchOnlyTheGuids()
    {
        var wanted = Actor.NewUser(new Nameid($"w{Guid.NewGuid():N}"[..20]));
        var other = Actor.NewUser(new Nameid($"o{Guid.NewGuid():N}"[..20]));

        await SaveAsync(context => context.Actors.AddRange(wanted, other));

        await AssertFilterAsync(wanted.Guid, other.Guid, async (context, guids) =>
            (await new UserRepository(context).GetManyInfoAsync(Everything, guids: guids))
                .Items.Select(u => u.Guid));
    }

    [Fact]
    public async Task UserGroups_ShouldMatchOnlyTheGuids()
    {
        var wanted = UserGroup.CreateUserGroup(new Nameid($"w{Guid.NewGuid():N}"[..20]));
        var other = UserGroup.CreateUserGroup(new Nameid($"o{Guid.NewGuid():N}"[..20]));

        await SaveAsync(context => context.UserGroups.AddRange(wanted, other));

        await AssertFilterAsync(wanted.Guid, other.Guid, async (context, guids) =>
            (await new UserGroupRepository(context).GetManyInfoAsync(Everything, guids: guids))
                .Items.Select(g => g.Guid));
    }

    [Fact]
    public async Task ServiceAccounts_ShouldMatchOnlyTheGuids()
    {
        var wanted = Actor.NewServiceAccount(new Nameid($"w{Guid.NewGuid():N}"[..20]), new PasswordHash("hash"));
        var other = Actor.NewServiceAccount(new Nameid($"o{Guid.NewGuid():N}"[..20]), new PasswordHash("hash"));

        await SaveAsync(context => context.Actors.AddRange(wanted, other));

        await AssertFilterAsync(wanted.Guid, other.Guid, async (context, guids) =>
            (await new ServiceAccountRepository(context).GetManyInfoAsync(Everything, guids: guids))
                .Items.Select(s => s.Guid));
    }

    [Fact]
    public async Task SupplyOrders_ShouldMatchOnlyTheGuids()
    {
        var wanted = SupplyOrder.NewSupplyOrder(new Name($"PO {Guid.NewGuid()}"), DateTimeOffset.UtcNow);
        var other = SupplyOrder.NewSupplyOrder(new Name($"PO {Guid.NewGuid()}"), DateTimeOffset.UtcNow);

        await SaveAsync(context => context.SupplyOrders.AddRange(wanted, other));

        await AssertFilterAsync(wanted.Guid, other.Guid, async (context, guids) =>
            (await new SupplyOrderRepository(context).GetManyInfoAsync(Everything, guids: guids))
                .Items.Select(o => o.Guid));
    }

    private async Task SaveAsync(Action<FargoDbContext> add)
    {
        await using var context = postgres.CreateContext();

        if (!await context.Partitions.AnyAsync(p => p.Guid == FargoCoreWellKnowGuids.GlobalPartitionGuid))
        {
            context.Partitions.Add(Partition.CreateGlobalPartition(new Name("global")));
        }

        add(context);

        await context.SaveChangesAsync();
    }

    private async Task AssertFilterAsync(
        Guid wanted,
        Guid other,
        Func<FargoDbContext, IReadOnlyCollection<Guid>?, Task<IEnumerable<Guid>>> list)
    {
        await using var context = postgres.CreateContext();

        Assert.Equal([wanted], await list(context, [wanted]));

        foreach (var noFilter in new IReadOnlyCollection<Guid>?[] { null, [] })
        {
            var unfiltered = (await list(context, noFilter)).ToList();

            Assert.Contains(wanted, unfiltered);
            Assert.Contains(other, unfiltered);
        }
    }
}
