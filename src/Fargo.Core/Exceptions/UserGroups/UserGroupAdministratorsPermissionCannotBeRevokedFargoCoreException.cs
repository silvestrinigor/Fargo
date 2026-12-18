using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;

namespace Fargo.Core.Exceptions.UserGroups;

/// <summary>
/// A permission removed from the built-in administrators user group, which always keeps every permission.
/// </summary>
public sealed class UserGroupAdministratorsPermissionCannotBeRevokedFargoCoreException(ActionType actionType)
    : FargoCoreException(
        FargoErrorCodes.UserGroupAdministratorsPermissionCannotBeRevoked,
        $"Cannot revoke the permission '{actionType}' from the administrators user group '{FargoCoreWellKnowGuids.AdministratorsUserGroupGuid}'.",
        FargoErrorType.InvalidOperation)
{
    public ActionType ActionType { get; } = actionType;
}
