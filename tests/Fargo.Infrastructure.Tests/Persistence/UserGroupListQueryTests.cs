using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.UserGroups;
using Fargo.Core.Common;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Entities.UserGroups;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The user group list returns the group's own columns, so its query does not read the permissions or partitions;
/// those come only from the get-by-guid query.
/// </summary>
public class UserGroupListQueryTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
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
    public async Task SummaryProjection_ShouldNotReadTheCollections()
    {
        await using var context = postgres.CreateContext();

        var sql = context.UserGroups.Select(UserGroupSummaryDtoMappings.Projection).ToQueryString();

        foreach (var fragment in new[] { "partition", "permission" })
        {
            Assert.DoesNotContain(fragment, sql, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task GetManyInfo_ShouldReturnTheSummaryOfEachUserGroup()
    {
        var nameid = new Nameid($"grp-{Guid.NewGuid():N}"[..20]);
        var group = UserGroup.CreateUserGroup(nameid);

        await using (var context = postgres.CreateContext())
        {
            context.UserGroups.Add(group);

            await context.SaveChangesAsync();
        }

        await using var readContext = postgres.CreateContext();

        var page = await new UserGroupRepository(readContext).GetManyInfoAsync(
            new Pagination(new Page(1), new Limit(50)),
            search: nameid.Value);

        var summary = Assert.Single(page.Items);

        Assert.Equal(group.Guid, summary.Guid);
        Assert.Equal(nameid, summary.Nameid);
        Assert.True(summary.IsActive);
        Assert.False(summary.IsAdminUserGroup);
        Assert.Null(summary.ParentUserGroup);
    }

    [Fact]
    public async Task GetManyInfo_RootsOnly_ReturnsOnlyGroupsWithoutAParent()
    {
        var token = Guid.NewGuid().ToString("N")[..10];
        var root = UserGroup.CreateUserGroup(new Nameid($"r{token}"));
        var child = UserGroup.CreateUserGroup(new Nameid($"c{token}"));
        child.SetParentUserGroup(root);

        await using (var context = postgres.CreateContext())
        {
            context.UserGroups.AddRange(root, child);

            await context.SaveChangesAsync();
        }

        await using var read = postgres.CreateContext();

        var page = await new UserGroupRepository(read).GetManyInfoAsync(
            new Pagination(new Page(1), new Limit(50)), search: token, rootsOnly: true);

        var guids = page.Items.Select(g => g.Guid).ToList();

        Assert.Contains(root.Guid, guids);
        Assert.DoesNotContain(child.Guid, guids);
    }

    [Fact]
    public async Task GetManyInfo_ParentUserGroupGuid_ReturnsOnlyDirectChildren()
    {
        var token = Guid.NewGuid().ToString("N")[..10];
        var root = UserGroup.CreateUserGroup(new Nameid($"r{token}"));
        var child = UserGroup.CreateUserGroup(new Nameid($"c{token}"));
        child.SetParentUserGroup(root);

        await using (var context = postgres.CreateContext())
        {
            context.UserGroups.AddRange(root, child);

            await context.SaveChangesAsync();
        }

        await using var read = postgres.CreateContext();

        var page = await new UserGroupRepository(read).GetManyInfoAsync(
            new Pagination(new Page(1), new Limit(50)), search: token, parentUserGroupGuid: root.Guid);

        var guids = page.Items.Select(g => g.Guid).ToList();

        Assert.Contains(child.Guid, guids);
        Assert.DoesNotContain(root.Guid, guids);
    }

    [Fact]
    public async Task GetManyInfo_WithoutVisibleParentGroup_ReturnsAccessOrphansNotTrueRoots()
    {
        var token = Guid.NewGuid().ToString("N")[..10];
        UserGroup hiddenParent, orphan, trueRoot;
        Partition visible;

        await using (var context = postgres.CreateContext())
        {
            var global = await context.Partitions.FirstAsync(p => p.Guid == FargoCoreWellKnowGuids.GlobalPartitionGuid);
            visible = Partition.CreatePartition(new Name($"p{token}"), global);

            // The parent sits in the global partition only, so an actor scoped to 'visible' cannot see it.
            hiddenParent = UserGroup.CreateUserGroup(new Nameid($"h{token}"));
            orphan = UserGroup.CreateUserGroup(new Nameid($"o{token}"));
            orphan.AddPartition(visible);
            orphan.SetParentUserGroup(hiddenParent);
            trueRoot = UserGroup.CreateUserGroup(new Nameid($"t{token}"));
            trueRoot.AddPartition(visible);

            context.Partitions.Add(visible);
            context.UserGroups.AddRange(hiddenParent, orphan, trueRoot);

            await context.SaveChangesAsync();
        }

        await using var read = postgres.CreateContext();

        var page = await new UserGroupRepository(read).GetManyInfoAsync(
            new Pagination(new Page(1), new Limit(50)),
            childOfAnyOfThesePartitions: [visible.Guid],
            withoutVisibleParentGroup: true);

        var guids = page.Items.Select(g => g.Guid).ToList();

        Assert.Contains(orphan.Guid, guids);       // parent not visible
        Assert.DoesNotContain(trueRoot.Guid, guids); // no parent at all
        Assert.DoesNotContain(hiddenParent.Guid, guids);
    }
}
