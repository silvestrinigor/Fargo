using UnitsNet;

namespace Fargo.Core.Entities.Items;

/// <summary>
/// The volume of some stock, and how many of its parts have no known volume and so count as zero.
/// </summary>
/// <param name="UnknownVolumeCount">
/// Items, or event-tracked articles, whose article has no volume. They add nothing to <see cref="Total"/>.
/// </param>
public sealed record ContentsVolume(Volume Total, int UnknownVolumeCount)
{
    public static ContentsVolume Zero { get; } = new(Volume.Zero, 0);

    public static ContentsVolume operator +(ContentsVolume left, ContentsVolume right)
    {
        ArgumentNullException.ThrowIfNull(left);

        ArgumentNullException.ThrowIfNull(right);

        return new(left.Total + right.Total, left.UnknownVolumeCount + right.UnknownVolumeCount);
    }
}
