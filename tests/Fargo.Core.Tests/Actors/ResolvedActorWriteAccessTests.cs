using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Partitions;

namespace Fargo.Core.Tests.Actors;

public class ResolvedActorWriteAccessTests
{
    private static readonly Guid Partition = Guid.NewGuid();

    private sealed record Partitioned(IReadOnlyCollection<Guid> PartitionGuids) : IPartitionedGuidsReadOnly;

    [Fact]
    public void ReadAccess_AllowsReadButNotWrite()
    {
        var actor = new ResolvedActor(
            Guid.NewGuid(), ActorType.User, [],
            readablePartitionAccess: [Partition],
            writablePartitionAccess: []);

        var entity = new Partitioned([Partition]);

        Assert.True(actor.HasAccess(entity));
        Assert.False(actor.HasWriteAccess(entity));
    }

    [Fact]
    public void WriteAccess_AllowsBothReadAndWrite()
    {
        var actor = new ResolvedActor(
            Guid.NewGuid(), ActorType.User, [],
            readablePartitionAccess: [Partition],
            writablePartitionAccess: [Partition]);

        var entity = new Partitioned([Partition]);

        Assert.True(actor.HasAccess(entity));
        Assert.True(actor.HasWriteAccess(entity));
    }

    [Fact]
    public void EntityWithoutPartitions_IsReadableAndWritable()
    {
        var actor = new ResolvedActor(Guid.NewGuid(), ActorType.User, [], [], []);

        var entity = new Partitioned([]);

        Assert.True(actor.HasAccess(entity));
        Assert.True(actor.HasWriteAccess(entity));
    }
}
