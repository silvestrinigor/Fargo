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
    /// The item cannot be found right now. It keeps its container and position; only the status changes. It does not
    /// count as stock while lost and can still be moved. Everything inside a lost container counts as lost too.
    /// </summary>
    Lost = 2,

    /// <summary>
    /// The item was consumed as a component when a kit was assembled. It lives inside the kit item, counts as no
    /// stock, and cannot change until the kit is disassembled, which restores it.
    /// </summary>
    Consumed = 3,
}
