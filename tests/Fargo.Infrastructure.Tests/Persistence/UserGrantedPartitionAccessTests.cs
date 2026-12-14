using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The partitions granted to a user, as opposed to the ones it reaches down the partition tree, are what a new entity
/// defaults to, so the query is checked against PostgreSQL.
/// </summary>
public class UserGrantedPartitionAccessTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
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
    public async Task GrantedToTheGlobalPartition_ShouldNotIncludeItsDescendants()
    {
        await using var context = postgres.CreateContext();

        var global = await context.Partitions.SingleAsync(p => p.Guid == FargoCoreWellKnowGuids.GlobalPartitionGuid);
        var child = Partition.CreatePartition(new Name($"child-{Guid.NewGuid():N}"[..20]), global);
        var actor = Actor.NewUser(new Nameid($"user-{Guid.NewGuid():N}"[..20]));
        actor.AddPartitionAccess(global);

        context.Partitions.Add(child);
        context.Actors.Add(actor);

        await context.SaveChangesAsync();

        var repository = new UserRepository(context);

        var granted = await repository.GetGrantedPartitionAccessGuidsFromUserAsync(actor.Guid);
        var reachable = await repository.GetAllActivePartitionAccessGuidsFromUserAsync(actor.Guid);

        Assert.Equal([global.Guid], granted);
        Assert.Contains(child.Guid, reachable);
    }

    [Fact]
    public async Task GrantedToAChildPartition_ShouldReturnOnlyThatPartition()
    {
        await using var context = postgres.CreateContext();

        var global = await context.Partitions.SingleAsync(p => p.Guid == FargoCoreWellKnowGuids.GlobalPartitionGuid);
        var child = Partition.CreatePartition(new Name($"child-{Guid.NewGuid():N}"[..20]), global);
        var actor = Actor.NewUser(new Nameid($"user-{Guid.NewGuid():N}"[..20]));
        actor.AddPartitionAccess(child);

        context.Partitions.Add(child);
        context.Actors.Add(actor);

        await context.SaveChangesAsync();

        var granted = await new UserRepository(context).GetGrantedPartitionAccessGuidsFromUserAsync(actor.Guid);

        Assert.Equal([child.Guid], granted);
    }
}
