using Fargo.Core.Entities.Items;

namespace Fargo.Infrastructure.Persistence.Entities;

/// <summary>
/// Stores the containment period as a start instant and an open-ended upper bound, and projects them onto
/// the domain's period bounds.
/// </summary>
/// <remarks>
/// The period is half-open <c>[ValidFrom, ValidTo)</c>. A current period has a <see langword="null"/>
/// <see cref="ValidTo"/>; the trigger on <c>items</c> closes it at the instant of a container change and
/// inserts a new open row. Rows are written only by the database, never appended from application code.
/// </remarks>
public class ItemParentContainerHistoryPostgresTemporal : ItemParentContainerHistory
{
    public int Id { get; set; }

    public DateTimeOffset ValidFrom { get; set; }

    /// <summary>
    /// Exclusive upper bound, or <see langword="null"/> while this row is the item's current state.
    /// </summary>
    public DateTimeOffset? ValidTo { get; set; }

    public override DateTimeOffset PeriodStart => ValidFrom;

    public override DateTimeOffset PeriodEnd => ValidTo ?? DateTimeOffset.MaxValue;

    // Used by EF Core to materialize rows; the period is supplied by the database.
    public ItemParentContainerHistoryPostgresTemporal(Guid itemGuid, Guid? parentItemContainerGuid) : base(itemGuid, parentItemContainerGuid)
    {
    }
}
