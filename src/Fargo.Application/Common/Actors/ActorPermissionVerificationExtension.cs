using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Common.Actors;

public static class ActorPermissionVerificationExtension
{
    public static void ThrowIfPermissionDenied(this ResolvedActor actor, ActionType action)
    {
        if (!actor.HasPermission(action))
        {
            throw new ActorPermissionDeniedFargoApplicationException(actor.Guid, actor.ActorType, action);
        }
    }
}
