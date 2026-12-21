using Fargo.Core.Entities;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Partitions;

namespace Fargo.Application.Common.Actors;

public static class ActorAccessVerificationExtension
{
    public static void ThrowIfAccessDenied<TEntity>(this ResolvedActor actor, TEntity entity)
        where TEntity : Entity, IPartitionedGuidsReadOnly
    {
        if (!actor.HasAccess(entity))
        {
            throw new ActorAccessDeniedFargoApplicationException(actor.Guid, actor.ActorType, entity.Guid, entity.EntityType);
        }
    }

    public static void ThrowIfAccessDenied(this ResolvedActor actor, Partition entity)
    {
        if (!actor.HasAccess(entity))
        {
            throw new ActorAccessDeniedFargoApplicationException(actor.Guid, actor.ActorType, entity.Guid, EntityType.Partition);
        }
    }

    /// <summary>
    /// Requires write (ReadAndWrite) access to the entity, for an edit, delete or other change. Read access alone
    /// is not enough.
    /// </summary>
    public static void ThrowIfWriteAccessDenied<TEntity>(this ResolvedActor actor, TEntity entity)
        where TEntity : Entity, IPartitionedGuidsReadOnly
    {
        if (!actor.HasWriteAccess(entity))
        {
            throw new ActorAccessDeniedFargoApplicationException(actor.Guid, actor.ActorType, entity.Guid, entity.EntityType);
        }
    }

    public static void ThrowIfWriteAccessDenied(this ResolvedActor actor, Partition entity)
    {
        if (!actor.HasWriteAccess(entity))
        {
            throw new ActorAccessDeniedFargoApplicationException(actor.Guid, actor.ActorType, entity.Guid, EntityType.Partition);
        }
    }
}
