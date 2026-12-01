namespace Fargo.Core.Events;

/// <remarks>
/// Stored in the database and in the <c>user_event_types</c> reference table, so the values are append-only.
/// There is no deletion event: the events of the user's actor are deleted with it.
/// </remarks>
public enum UserEventType : short
{
    Created = 1,
    Edited = 2,
    Activated = 3,
    Deactivated = 4,
    PermissionsChanged = 5,
    UserGroupsChanged = 6,
    PartitionsChanged = 7,
    PasswordReset = 8,
    PasswordExpirationChanged = 9,
}
