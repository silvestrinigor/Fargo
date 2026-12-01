namespace Fargo.Core.Events;

/// <remarks>
/// Stored in the database and in the <c>partition_event_types</c> reference table, so the values are append-only.
/// There is no deletion event: the events of the partition are deleted with it.
/// </remarks>
public enum PartitionEventType : short
{
    Created = 1,
    Edited = 2,
    ParentChanged = 3,
}
