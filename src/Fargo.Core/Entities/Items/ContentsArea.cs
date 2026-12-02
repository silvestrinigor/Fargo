using UnitsNet;

namespace Fargo.Core.Entities.Items;

/// <summary>
/// The floor space of some stock, and how many of its parts have no known footprint and so count as zero.
/// </summary>
/// <param name="UnknownAreaCount">
/// Items, or event-tracked articles, whose article has no footprint. They add nothing to <see cref="Total"/>.
/// </param>
public sealed record ContentsArea(Area Total, int UnknownAreaCount)
{
    public static ContentsArea Zero { get; } = new(Area.Zero, 0);

    public static ContentsArea operator +(ContentsArea left, ContentsArea right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        return new(left.Total + right.Total, left.UnknownAreaCount + right.UnknownAreaCount);
    }
}