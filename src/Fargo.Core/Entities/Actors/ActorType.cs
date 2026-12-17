namespace Fargo.Core.Entities.Actors;

public enum ActorType : byte
{
    User = 1,

    /// <summary>
    /// Non-interactive machine identity authenticated through the client-credentials flow.
    /// </summary>
    Service = 2,

    /// <summary>
    /// The application itself, acting for its native background services (initialization, maintenance, the outbox
    /// relay). There is exactly one, <see cref="Common.FargoCoreWellKnowGuids.SystemActorGuid"/>. It cannot sign in,
    /// holds no permissions or partition access, and cannot be edited or deleted.
    /// </summary>
    System = 3
}
