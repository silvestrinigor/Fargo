namespace Fargo.Core.Entities.Items;

/// <remarks>
/// Stored in the database and in the <c>item_status_types</c> reference table, so the values are append-only.
/// </remarks>
public enum ItemStatus : short
{
    /// <summary>
    /// The item exists where it is, in a container or loose.
    /// </summary>
    Active = 1,

    /// <summary>
    /// The item cannot be found. It is in no container, so it is in no inventory and takes no capacity, and it cannot be
    /// moved until it is found. What is inside a lost container stays inside it.
    /// </summary>
    Lost = 2,
}
