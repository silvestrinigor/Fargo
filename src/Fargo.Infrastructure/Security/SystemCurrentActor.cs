using Fargo.Application.Common.Actors;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;

namespace Fargo.Infrastructure.Security;

/// <summary>
/// The current actor for native background-service hosts (initialization, maintenance, the outbox relay): the
/// built-in <see cref="FargoCoreWellKnowGuids.SystemActorGuid"/>. These hosts have no HTTP request and no signed-in
/// user, so their commands run as the System actor.
/// </summary>
public sealed class SystemCurrentActor : ICurrentActor
{
    public Guid Guid => FargoCoreWellKnowGuids.SystemActorGuid;

    public ActorType ActorType => ActorType.System;

    public bool IsAuthenticated => true;
}
