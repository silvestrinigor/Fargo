using Fargo.Core.Common;
using UnitsNet;

namespace Fargo.Core.Exceptions.Items;

/// <summary>
/// A container that would hold more than its maximum mass.
/// </summary>
/// <param name="unknownCount">Items or articles with no mass, counted as zero.</param>
public sealed class ItemContainerMaxMassExceededFargoCoreException(
    Guid containerGuid,
    Mass projected,
    Mass maxMass,
    int unknownCount)
    : FargoCoreException(
        FargoErrorCodes.ItemContainerMaxMassExceeded,
        $"Container '{containerGuid}' would hold {projected.ToUnit(maxMass.Unit)}, more than its maximum mass of {maxMass}."
        + (unknownCount == 0 ? string.Empty : $" {unknownCount} of the items or articles have no mass and count as zero."),
        FargoErrorType.InvalidOperation)
{
    public Guid ContainerGuid { get; } = containerGuid;

    public Mass Projected { get; } = projected;

    public Mass MaxMass { get; } = maxMass;

    public int UnknownCount { get; } = unknownCount;
}
