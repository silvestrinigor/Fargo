using UnitsNet;

namespace Fargo.Core.Entities.Items;

/// <summary>
/// The mass of some stock, and how many of its parts have no known mass and so count as zero.
/// </summary>
/// <param name="UnknownMassCount">
/// Items, or event-tracked articles, whose article has no mass. They add nothing to <see cref="Total"/>.
/// </param>
public sealed record ContentsMass(Mass Total, int UnknownMassCount)
{
    public static ContentsMass Zero { get; } = new(Mass.Zero, 0);

    public static ContentsMass operator +(ContentsMass left, ContentsMass right)
    {
        ArgumentNullException.ThrowIfNull(left);

        ArgumentNullException.ThrowIfNull(right);

        return new(left.Total + right.Total, left.UnknownMassCount + right.UnknownMassCount);
    }
}
