using Fargo.Core.Common;

namespace Fargo.Core.Exceptions.Items;

/// <summary>
/// An item placed in a container that already holds the maximum quantity allowed for its article.
/// </summary>
public sealed class ItemContainerMaxQuantityExceededFargoCoreException(
    Guid itemGuid,
    Guid containerGuid,
    Guid articleGuid,
    double maxQuantity)
    : FargoCoreException(
        FargoErrorCodes.ItemContainerMaxQuantityExceeded,
        $"Item '{itemGuid}' cannot be placed inside container '{containerGuid}' because it would exceed the maximum allowed quantity ({maxQuantity}) of article '{articleGuid}' for the container.",
        FargoErrorType.InvalidOperation)
{
    public Guid ItemGuid { get; } = itemGuid;

    public Guid ContainerGuid { get; } = containerGuid;

    public Guid ArticleGuid { get; } = articleGuid;

    public double MaxQuantity { get; } = maxQuantity;
}
