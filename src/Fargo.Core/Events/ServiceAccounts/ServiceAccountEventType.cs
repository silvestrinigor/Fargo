namespace Fargo.Core.Events;

/// <remarks>
/// Stored in the database and in the <c>service_account_event_types</c> reference table, so the values are append-only.
/// There is no deletion event: the events of the service account's actor are deleted with it.
/// </remarks>
public enum ServiceAccountEventType : short
{
    Created = 1,
    Edited = 2,
    Activated = 3,
    Deactivated = 4,
    PermissionsChanged = 5,
    PartitionsChanged = 6,
    SecretRotated = 7,
}
