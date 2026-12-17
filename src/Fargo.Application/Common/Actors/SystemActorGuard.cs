using Fargo.Application.Common.Exceptions;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Common.Actors;

/// <summary>
/// Guards operations that only a native Fargo service may run. Such operations authorize by identity, not by
/// permission: the System actor holds no permissions, so it can never pass a normal permission check.
/// </summary>
public static class SystemActorGuard
{
    /// <exception cref="FargoApplicationException">The caller is not the built-in System actor.</exception>
    public static void ThrowIfNotSystemActor(this ICurrentActor currentActor)
    {
        ArgumentNullException.ThrowIfNull(currentActor);

        if (currentActor.ActorType != ActorType.System || currentActor.Guid != FargoCoreWellKnowGuids.SystemActorGuid)
        {
            throw new FargoApplicationException(
                FargoErrorCodes.ActorNotSystem,
                "This operation can only be performed by the built-in System actor.",
                FargoErrorType.NotAuthorized);
        }
    }
}
