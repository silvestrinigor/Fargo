namespace Fargo.Core.Events;

/// <remarks>
/// Stored in the database and in the <c>container_event_types</c> reference table, so the values are append-only.
/// There is no deletion event: the events of the container are deleted with it.
/// </remarks>
public enum ContainerEventType : short
{
    /// <summary>
    /// The mass inside the container moved it into another <see cref="CapacityBand"/>.
    /// </summary>
    CapacityChanged = 1,
}