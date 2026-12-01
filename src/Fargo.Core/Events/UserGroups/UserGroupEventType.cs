namespace Fargo.Core.Events;

/// <remarks>
/// Stored in the database and in the <c>user_group_event_types</c> reference table, so the values are append-only.
/// There is no deletion event: the events of the user group are deleted with it.
/// </remarks>
public enum UserGroupEventType : short
{
    Created = 1,
    Edited = 2,
    Activated = 3,
    Deactivated = 4,
    PermissionsChanged = 5,
    PartitionsChanged = 6,
    ParentChanged = 7,
}
