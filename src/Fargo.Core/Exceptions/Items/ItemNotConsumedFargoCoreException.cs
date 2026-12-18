using Fargo.Core.Common;
using Fargo.Core.Entities.Items;

namespace Fargo.Core.Exceptions.Items;

/// <summary>
/// An item restored while it is not consumed.
/// </summary>
public sealed class ItemNotConsumedFargoCoreException(Guid itemGuid, ItemStatus status)
    : FargoCoreException(
        FargoErrorCodes.ItemNotConsumed,
        $"Only a consumed item can be restored; item '{itemGuid}' is {status}.",
        FargoErrorType.InvalidOperation)
{
    public Guid ItemGuid { get; } = itemGuid;

    public ItemStatus Status { get; } = status;
}
