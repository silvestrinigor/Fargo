using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Users;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The user list returns the user's own columns, so its query does not read the permissions, partitions or user
/// groups; those come only from the get-by-guid query.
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

        foreach (var fragment in new[] { "partition", "permission", "user_group" })
        {
            Assert.DoesNotContain(fragment, sql, StringComparison.OrdinalIgnoreCase);
        }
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
    }
}
