using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos;
using Fargo.Application.Exceptions.Actors;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Common.Actors;

public static class ActorPermissionChangeExtensions
{
    /// <remarks>
    /// Every change is checked one by one: the actor must hold the permission it grants, denies or clears,
    /// so it can neither hand out, block nor take away what it does not have itself. Granting and denying
    /// both upsert the explicit record on the target; clearing removes it.
    /// </remarks>
    public static void ApplyPermissionsChange(
        this ResolvedActor actor,
        PermissionsChangePlan plan,
        Action<ActionType, bool> set,
        Action<ActionType> clear)
    {
        foreach (var permission in plan.ToGrant)
        {
            actor.ThrowIfPermissionDenied(permission);

            set(permission, false);
        }

        foreach (var permission in plan.ToDeny)
        {
            actor.ThrowIfPermissionDenied(permission);

            set(permission, true);
        }

        foreach (var permission in plan.ToRemove)
        {
            actor.ThrowIfPermissionDenied(permission);

            clear(permission);
        }
    }

    /// <summary>
    /// An actor cannot change its own permissions, so it can neither lock itself out nor widen its own access.
    /// </summary>
    public static void ThrowIfChangingOwnPermissions(this ResolvedActor actor, Guid targetActorGuid, ActorType targetActorType)
    {
        if (actor.Guid == targetActorGuid && actor.ActorType == targetActorType)
        {
            throw new FargoApplicationException(
                FargoErrorCodes.ActorCannotChangeOwnPermissions,
                $"The actor '{actor.Guid}' cannot change its own permissions.",
                FargoErrorType.InvalidOperation);
        }
    }

    /// <summary>
    /// Runs before the target is loaded so a malformed request fails without touching the database.
    /// </summary>
    public static PermissionsChangePlan ValidatePermissionsChange(
        PermissionsChangeDto change)
    {
        ArgumentNullException.ThrowIfNull(change);

        IReadOnlyList<ActionType> toGrant = [.. (change.PermissionsToGrant ?? []).Distinct()];
        IReadOnlyList<ActionType> toDeny = [.. (change.PermissionsToDeny ?? []).Distinct()];
        IReadOnlyList<ActionType> toRemove = [.. (change.PermissionsToRemove ?? []).Distinct()];

        if (toGrant.Count == 0 && toDeny.Count == 0 && toRemove.Count == 0)
        {
            throw new FargoApplicationException(
                FargoErrorCodes.ActorPermissionChangeEmpty,
                "Specify at least one permission to grant, deny or remove.",
                FargoErrorType.InvalidOperation);
        }

        // The same permission cannot be in more than one list: the outcome would be ambiguous.
        var conflicting = toGrant.Intersect(toDeny)
            .Concat(toGrant.Intersect(toRemove))
            .Concat(toDeny.Intersect(toRemove))
            .Distinct()
            .ToList();

        if (conflicting.Count > 0)
        {
            throw new ActorPermissionChangeConflictingFargoApplicationException(conflicting);
        }

        return new PermissionsChangePlan(toGrant, toDeny, toRemove);
    }
}

/// <summary>
/// The validated, de-duplicated form of a <see cref="PermissionsChangeDto"/>.
/// </summary>
public sealed record PermissionsChangePlan(
    IReadOnlyList<ActionType> ToGrant,
    IReadOnlyList<ActionType> ToDeny,
    IReadOnlyList<ActionType> ToRemove
);
