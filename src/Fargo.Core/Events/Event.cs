namespace Fargo.Core.Events;

public abstract class Event
{
    public Guid Guid { get; protected init; } = Guid.NewGuid();

    public EventType EventType { get; protected init; }

    /// <summary>
    /// The actor that caused the event, or <see cref="Common.FargoCoreWellKnowGuids.SystemActorGuid"/>. It is not a
    /// foreign key: the event stays when the actor is deleted, so the guid may name an actor that no longer exists.
    /// </summary>
    public Guid ActorGuid { get; protected init; }

    /// <summary>
    /// UTC instant at which the event occurred. Set by the caller from the application clock, and can be back-dated (for
    /// example when importing history). Point-in-time evaluations consider only events at or before
    /// the evaluated instant.
    /// </summary>
    public DateTimeOffset OccurredAt { get; protected init; }
}
