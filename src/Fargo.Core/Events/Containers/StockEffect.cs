namespace Fargo.Core.Events;

/// <summary>
/// How a stock event changed the own stock of the container that owns it: the stock directly inside it, nested
/// containers not included.
/// </summary>
/// <remarks>
/// Stored in the database and in the <c>stock_effects</c> reference table, so the values are append-only. It is not
/// about leaving the container: stock moved from a container into one nested inside it decreases the own stock of the
/// outer container, and the stock is still inside it.
/// </remarks>
public enum StockEffect : short
{
    Increase = 1,

    Decrease = 2,
}
