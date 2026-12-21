using Fargo.Core.Entities.Actors;

namespace Fargo.Core.Tests.Actors;

public class ActorAuthorizationResolverTests
{
    // A small tree: root -> a -> b.
    private static readonly Guid Root = Guid.NewGuid();
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();

    private static readonly IReadOnlyDictionary<Guid, Guid?> Tree = new Dictionary<Guid, Guid?>
    {
        [Root] = null,
        [A] = Root,
        [B] = A,
    };

    private static ResolvedAuthorization Resolve(
        IEnumerable<PartitionAccessRecord>? actor = null,
        IEnumerable<PartitionAccessRecord>? group = null,
        IEnumerable<ActorPermissionRecord>? actorPerms = null,
        IEnumerable<ActorPermissionRecord>? groupPerms = null)
        => ActorAuthorizationResolver.Resolve(
            actor ?? [], group ?? [], Tree, actorPerms ?? [], groupPerms ?? []);

    [Fact]
    public void ReadGrant_IsReadableButNotWritable()
    {
        var result = Resolve(actor: [new(A, PartitionAccessType.Read, false)]);

        Assert.Contains(A, result.ReadablePartitionGuids);
        Assert.DoesNotContain(A, result.WritablePartitionGuids);
    }

    [Fact]
    public void ReadAndWriteGrant_IsReadableAndWritable()
    {
        var result = Resolve(actor: [new(A, PartitionAccessType.ReadAndWrite, false)]);

        Assert.Contains(A, result.ReadablePartitionGuids);
        Assert.Contains(A, result.WritablePartitionGuids);
    }

    [Fact]
    public void Access_FlowsDownToDescendants()
    {
        var result = Resolve(actor: [new(Root, PartitionAccessType.ReadAndWrite, false)]);

        Assert.Contains(B, result.ReadablePartitionGuids);
        Assert.Contains(B, result.WritablePartitionGuids);
    }

    [Fact]
    public void ReadAndWriteWinsOverReadAtTheSameLevel_AcrossGroups()
    {
        var result = Resolve(group:
        [
            new(A, PartitionAccessType.Read, false),
            new(A, PartitionAccessType.ReadAndWrite, false),
        ]);

        Assert.Contains(A, result.WritablePartitionGuids);
    }

    [Fact]
    public void DenyOnDescendant_OverridesGrantInheritedFromAncestor()
    {
        var result = Resolve(actor:
        [
            new(Root, PartitionAccessType.ReadAndWrite, false),
            new(B, PartitionAccessType.ReadAndWrite, true),
        ]);

        Assert.Contains(A, result.ReadablePartitionGuids);
        Assert.DoesNotContain(B, result.ReadablePartitionGuids);
    }

    [Fact]
    public void ActorDeny_OverridesGroupGrant()
    {
        var result = Resolve(
            actor: [new(A, PartitionAccessType.ReadAndWrite, true)],
            group: [new(A, PartitionAccessType.ReadAndWrite, false)]);

        Assert.DoesNotContain(A, result.ReadablePartitionGuids);
    }

    [Fact]
    public void ActorGrant_OverridesGroupDeny()
    {
        var result = Resolve(
            actor: [new(A, PartitionAccessType.ReadAndWrite, false)],
            group: [new(A, PartitionAccessType.ReadAndWrite, true)]);

        Assert.Contains(A, result.WritablePartitionGuids);
    }

    [Fact]
    public void GroupGrant_AppliesWhenActorHasNoRecord()
    {
        var result = Resolve(group: [new(A, PartitionAccessType.Read, false)]);

        Assert.Contains(A, result.ReadablePartitionGuids);
        Assert.DoesNotContain(A, result.WritablePartitionGuids);
    }

    [Fact]
    public void GroupDeny_WinsOverGroupGrant()
    {
        var result = Resolve(group:
        [
            new(A, PartitionAccessType.ReadAndWrite, false),
            new(A, PartitionAccessType.ReadAndWrite, true),
        ]);

        Assert.DoesNotContain(A, result.ReadablePartitionGuids);
    }

    [Fact]
    public void GrantedPartitions_AreTheDirectGrantsOnly()
    {
        var result = Resolve(actor: [new(A, PartitionAccessType.ReadAndWrite, false)]);

        Assert.Contains(A, result.GrantedPartitionGuids);
        Assert.DoesNotContain(B, result.GrantedPartitionGuids);
        Assert.DoesNotContain(Root, result.GrantedPartitionGuids);
    }

    [Fact]
    public void Permission_ActorDenyOverridesGroupGrant()
    {
        var result = Resolve(
            actorPerms: [new(ActionType.EditArticle, true)],
            groupPerms: [new(ActionType.EditArticle, false)]);

        Assert.DoesNotContain(ActionType.EditArticle, result.Permissions);
    }

    [Fact]
    public void Permission_GroupGrantAppliesWhenActorUndefined()
    {
        var result = Resolve(groupPerms: [new(ActionType.EditArticle, false)]);

        Assert.Contains(ActionType.EditArticle, result.Permissions);
    }

    [Fact]
    public void Permission_GroupDenyWinsOverGroupGrant()
    {
        var result = Resolve(groupPerms:
        [
            new(ActionType.EditArticle, false),
            new(ActionType.EditArticle, true),
        ]);

        Assert.DoesNotContain(ActionType.EditArticle, result.Permissions);
    }
}
