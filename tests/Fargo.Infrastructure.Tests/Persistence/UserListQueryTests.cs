using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Users;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Entities.UserGroups;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The user list returns the user's own columns and its user group memberships, so its query does not read the
/// permissions or partitions; those come only from the get-by-guid query.
/// </summary>
public class UserListQueryTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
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

        var sql = context.Users.Select(UserSummaryDtoMappings.Projection).ToQueryString();

        foreach (var fragment in new[] { "partition", "permission" })
        {
            Assert.DoesNotContain(fragment, sql, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task GetManyInfo_ShouldReturnTheGroupsTheUserBelongsTo()
    {
        var nameid = new Nameid($"grp-{Guid.NewGuid():N}"[..20]);
        var actor = Actor.NewUser(nameid);
        var first = UserGroup.CreateUserGroup(new Nameid($"ga-{Guid.NewGuid():N}"[..20]));
        var second = UserGroup.CreateUserGroup(new Nameid($"gb-{Guid.NewGuid():N}"[..20]));

        await using (var context = postgres.CreateContext())
        {
            actor.User!.AddUserGroup(first);
            actor.User!.AddUserGroup(second);
            context.Actors.Add(actor);

            await context.SaveChangesAsync();
        }

        await using var readContext = postgres.CreateContext();

        var page = await new UserRepository(readContext).GetManyInfoAsync(
            new Pagination(new Page(1), new Limit(50)),
            search: nameid.Value);

        var summary = Assert.Single(page.Items);

        Assert.Equivalent(new[] { first.Guid, second.Guid }, summary.UserGroups);
    }

    [Fact]
    public async Task GetManyInfo_ShouldReturnTheSummaryOfEachUser()
    {
        var nameid = new Nameid($"lst-{Guid.NewGuid():N}"[..20]);
        var actor = Actor.NewUser(nameid);

        await using (var context = postgres.CreateContext())
        {
            context.Actors.Add(actor);

            await context.SaveChangesAsync();
        }

        await using var readContext = postgres.CreateContext();

        var page = await new UserRepository(readContext).GetManyInfoAsync(
            new Pagination(new Page(1), new Limit(50)),
            search: nameid.Value);

        var summary = Assert.Single(page.Items);

        Assert.Equal(actor.Guid, summary.Guid);
        Assert.Equal(nameid, summary.Nameid);
        Assert.True(summary.IsActive);
        Assert.False(summary.IsAdmin);
        Assert.Empty(summary.UserGroups);
    }

    [Fact]
    public async Task GetManyInfo_ShouldMatchByFullGuid()
    {
        var actor = Actor.NewUser(new Nameid($"gid-{Guid.NewGuid():N}"[..20]));

        await using (var context = postgres.CreateContext())
        {
            context.Actors.Add(actor);

            await context.SaveChangesAsync();
        }

        await using var readContext = postgres.CreateContext();

        var page = await new UserRepository(readContext).GetManyInfoAsync(
            new Pagination(new Page(1), new Limit(50)),
            search: actor.Guid.ToString());

        var summary = Assert.Single(page.Items);
        Assert.Equal(actor.Guid, summary.Guid);
    }

    [Fact]
    public async Task GetManyInfo_UserGroupGuids_ReturnsOnlyMembersOfThoseGroups()
    {
        var token = Guid.NewGuid().ToString("N")[..10];
        var group = UserGroup.CreateUserGroup(new Nameid($"g{token}"));
        var member = Actor.NewUser(new Nameid($"m{token}"));
        var other = Actor.NewUser(new Nameid($"o{token}"));

        await using (var context = postgres.CreateContext())
        {
            member.User!.AddUserGroup(group);
            context.Actors.AddRange(member, other);

            await context.SaveChangesAsync();
        }

        await using var read = postgres.CreateContext();

        var page = await new UserRepository(read).GetManyInfoAsync(
            new Pagination(new Page(1), new Limit(50)), search: token, userGroupGuids: [group.Guid]);

        var guids = page.Items.Select(u => u.Guid).ToList();

        Assert.Contains(member.Guid, guids);
        Assert.DoesNotContain(other.Guid, guids);
    }

    [Fact]
    public async Task GetManyInfo_Ungrouped_ReturnsOnlyUsersInNoGroup()
    {
        var token = Guid.NewGuid().ToString("N")[..10];
        var group = UserGroup.CreateUserGroup(new Nameid($"g{token}"));
        var member = Actor.NewUser(new Nameid($"m{token}"));
        var loner = Actor.NewUser(new Nameid($"l{token}"));

        await using (var context = postgres.CreateContext())
        {
            member.User!.AddUserGroup(group);
            context.Actors.AddRange(member, loner);

            await context.SaveChangesAsync();
        }

        await using var read = postgres.CreateContext();

        var page = await new UserRepository(read).GetManyInfoAsync(
            new Pagination(new Page(1), new Limit(50)), search: token, ungrouped: true);

        var guids = page.Items.Select(u => u.Guid).ToList();

        Assert.Contains(loner.Guid, guids);
        Assert.DoesNotContain(member.Guid, guids);
    }

    [Fact]
    public async Task GetManyInfo_WithoutVisibleGroup_ReturnsUsersWhoseEveryGroupIsHidden()
    {
        var token = Guid.NewGuid().ToString("N")[..10];
        UserGroup hiddenGroup, visibleGroup;
        Actor hiddenOnly, hasVisible;
        Partition visible;

        await using (var context = postgres.CreateContext())
        {
            var global = await context.Partitions.FirstAsync(p => p.Guid == FargoCoreWellKnowGuids.GlobalPartitionGuid);
            visible = Partition.CreatePartition(new Name($"p{token}"), global);

            hiddenGroup = UserGroup.CreateUserGroup(new Nameid($"h{token}"));   // global only, not visible
            visibleGroup = UserGroup.CreateUserGroup(new Nameid($"v{token}"));
            visibleGroup.AddPartition(visible);

            // Both users are reachable (in 'visible'); they differ only in whether their group is visible.
            hiddenOnly = Actor.NewUser(new Nameid($"m{token}"));
            hiddenOnly.AddPartition(visible);
            hiddenOnly.User!.AddUserGroup(hiddenGroup);

            hasVisible = Actor.NewUser(new Nameid($"g{token}"));
            hasVisible.AddPartition(visible);
            hasVisible.User!.AddUserGroup(visibleGroup);

            context.Partitions.Add(visible);
            context.UserGroups.AddRange(hiddenGroup, visibleGroup);
            context.Actors.AddRange(hiddenOnly, hasVisible);

            await context.SaveChangesAsync();
        }

        await using var read = postgres.CreateContext();

        var page = await new UserRepository(read).GetManyInfoAsync(
            new Pagination(new Page(1), new Limit(50)),
            childOfAnyOfThesePartitions: [visible.Guid],
            withoutVisibleGroup: true);

        var guids = page.Items.Select(u => u.Guid).ToList();

        Assert.Contains(hiddenOnly.Guid, guids);     // only membership is a hidden group
        Assert.DoesNotContain(hasVisible.Guid, guids); // belongs to a visible group
    }
}
