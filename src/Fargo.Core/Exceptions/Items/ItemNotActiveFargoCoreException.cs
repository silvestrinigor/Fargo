using Fargo.Core.Common;
using Fargo.Core.Entities.Items;

namespace Fargo.Core.Exceptions.Items;

/// <summary>
/// An item consumed while it is not active.
/// </summary>
public sealed class ItemNotActiveFargoCoreException(Guid itemGuid, ItemStatus status)
    : FargoCoreException(
        FargoErrorCodes.ItemNotActive,
        $"Only an active item can be consumed; item '{itemGuid}' is {status}.",
        FargoErrorType.InvalidOperation)
{
    public Guid ItemGuid { get; } = itemGuid;

    public ItemStatus Status { get; } = status;
}
