using Fargo.Core.Common;
using UnitsNet;

namespace Fargo.Core.Exceptions.Items;

/// <summary>
/// A container that would hold more than its maximum volume.
/// </summary>
/// <param name="unknownCount">Items or articles with no volume, counted as zero.</param>
public sealed class ItemContainerMaxVolumeExceededFargoCoreException(
    Guid containerGuid,
    Volume projected,
    Volume maxVolume,
    int unknownCount)
    : FargoCoreException(
        FargoErrorCodes.ItemContainerMaxVolumeExceeded,
        $"Container '{containerGuid}' would hold {projected.ToUnit(maxVolume.Unit)}, more than its maximum volume of {maxVolume}."
        + (unknownCount == 0 ? string.Empty : $" {unknownCount} of the items or articles have no volume and count as zero."),
        FargoErrorType.InvalidOperation)
{
    public Guid ContainerGuid { get; } = containerGuid;

    public Volume Projected { get; } = projected;

    public Volume MaxVolume { get; } = maxVolume;

    public int UnknownCount { get; } = unknownCount;
}
