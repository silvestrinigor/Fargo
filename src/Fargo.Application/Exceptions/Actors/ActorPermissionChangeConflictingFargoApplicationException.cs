using Fargo.Application.Common.Exceptions;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Exceptions.Actors;

/// <summary>
/// A permission change that adds and removes the same permissions.
/// </summary>
public sealed class ActorPermissionChangeConflictingFargoApplicationException(IReadOnlyList<ActionType> permissions)
    : FargoApplicationException(
        FargoErrorCodes.ActorPermissionChangeConflicting,
        $"The permission(s) {string.Join(", ", permissions)} cannot be added and removed in the same request.",
        FargoErrorType.InvalidOperation)
{
    public IReadOnlyList<ActionType> Permissions { get; } = permissions;
}
