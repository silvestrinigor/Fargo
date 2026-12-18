using Fargo.Application.Common.Exceptions;
using Fargo.Core.Common;
using Fargo.Core.Entities.Items;

namespace Fargo.Application.Exceptions.Items;

/// <summary>
/// A kit item disassembled while it is not active.
/// </summary>
public sealed class KitItemNotActiveFargoApplicationException(Guid kitItemGuid, ItemStatus status)
    : FargoApplicationException(
        FargoErrorCodes.ItemNotActive,
        $"Kit item '{kitItemGuid}' is {status}, so it cannot be disassembled.",
        FargoErrorType.InvalidOperation)
{
    public Guid KitItemGuid { get; } = kitItemGuid;

    public ItemStatus Status { get; } = status;
}
