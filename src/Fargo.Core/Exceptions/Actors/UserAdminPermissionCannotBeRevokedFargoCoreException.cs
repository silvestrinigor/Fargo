using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;

namespace Fargo.Core.Exceptions.Actors;

/// <summary>
/// A permission removed from the built-in administrator user, who always keeps every permission.
/// </summary>
public sealed class UserAdminPermissionCannotBeRevokedFargoCoreException(ActionType actionType)
    : FargoCoreException(
        FargoErrorCodes.UserAdminPermissionCannotBeRevoked,
        $"Cannot revoke permission '{actionType}' from the admin user '{FargoCoreWellKnowGuids.AdminUserGuid}'.",
        FargoErrorType.InvalidOperation)
{
    public ActionType ActionType { get; } = actionType;
}
