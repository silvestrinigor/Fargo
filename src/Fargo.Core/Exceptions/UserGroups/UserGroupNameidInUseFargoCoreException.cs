using Fargo.Core.Common;
using Fargo.Core.Informations;

namespace Fargo.Core.Exceptions.UserGroups;

/// <summary>
/// A user group nameid that another user group already has.
/// </summary>
public sealed class UserGroupNameidInUseFargoCoreException(Nameid nameid)
    : FargoCoreException(
        FargoErrorCodes.UserGroupNameidInUse,
        $"A user group with Nameid '{nameid}' already exists.",
        FargoErrorType.Conflict)
{
    public Nameid Nameid { get; } = nameid;
}
