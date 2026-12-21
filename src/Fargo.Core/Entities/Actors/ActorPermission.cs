namespace Fargo.Core.Entities.Actors;

/// <summary>
/// A permission granted directly to an actor.
/// </summary>
public class ActorPermission
{
    public Guid ActorGuid { get; private init; }

    public Actor Actor { get; private init; }

    public ActionType ActionType { get; private init; }

    /// <summary>
    /// <see langword="true"/> when this record denies the permission rather than granting it.
    /// </summary>
    public bool IsDenied { get; private set; }

    // Required by EF Core.
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor.
    private ActorPermission()
#pragma warning restore CS8618
    {
    }

    internal ActorPermission(Actor actor, ActionType actionType, bool isDenied = false)
    {
        ArgumentNullException.ThrowIfNull(actor);

        Actor = actor;
        ActorGuid = actor.Guid;
        ActionType = actionType;
        IsDenied = isDenied;
    }

    internal void SetDenied(bool isDenied) => IsDenied = isDenied;
}
