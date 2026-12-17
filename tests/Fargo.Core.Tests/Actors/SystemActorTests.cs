using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Informations;

namespace Fargo.Core.Tests.Actors;

public class SystemActorTests
{
    private static Actor System() => Actor.NewSystemActor(new Nameid("system"));

    [Fact]
    public void NewSystemActor_HasTheWellKnownGuidAndSystemType()
    {
        var system = System();

        Assert.Equal(FargoCoreWellKnowGuids.SystemActorGuid, system.Guid);
        Assert.Equal(ActorType.System, system.ActorType);
        Assert.True(system.IsActive);
    }

    [Fact]
    public void NewSystemActor_HasNoSatelliteNoPermissionsNoPartitions()
    {
        var system = System();

        Assert.Null(system.User);
        Assert.Null(system.ServiceAccount);
        Assert.Empty(system.Permissions);
        Assert.Empty(system.Partitions);
        Assert.Empty(system.PartitionAccesses);
    }

    [Fact]
    public void Deactivate_OnSystemActor_Throws()
    {
        var exception = Assert.ThrowsAny<FargoCoreException>(() => System().Deactivate());

        Assert.Equal(FargoErrorCodes.ActorSystemCannotBeModified, exception.Code);
    }

    [Fact]
    public void AddPermission_OnSystemActor_Throws()
    {
        var exception = Assert.ThrowsAny<FargoCoreException>(() => System().AddPermission(ActionType.ReadArticle));

        Assert.Equal(FargoErrorCodes.ActorSystemCannotBeModified, exception.Code);
    }

    [Fact]
    public void AddPartition_OnSystemActor_Throws()
    {
        var global = Partition.CreateGlobalPartition(new Name("Global"));

        var exception = Assert.ThrowsAny<FargoCoreException>(() => System().AddPartition(global));

        Assert.Equal(FargoErrorCodes.ActorSystemCannotBeModified, exception.Code);
    }

    [Fact]
    public void AddPartitionAccess_OnSystemActor_Throws()
    {
        var global = Partition.CreateGlobalPartition(new Name("Global"));

        var exception = Assert.ThrowsAny<FargoCoreException>(() => System().AddPartitionAccess(global));

        Assert.Equal(FargoErrorCodes.ActorSystemCannotBeModified, exception.Code);
    }
}
