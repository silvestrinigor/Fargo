using Fargo.Core.Common;
using Fargo.Core.Entities.SupplyOrders;

namespace Fargo.Core.Exceptions.SupplyOrders;

/// <summary>
/// An operation the current status of a supply order does not allow. Each operation has its own subclass and code.
/// </summary>
public abstract class SupplyOrderStatusFargoCoreException(string code, string message, SupplyOrderStatus status)
    : FargoCoreException(code, message, FargoErrorType.InvalidOperation)
{
    public SupplyOrderStatus Status { get; } = status;
}

/// <summary>An order placed while it is not a draft.</summary>
public sealed class SupplyOrderNotDraftFargoCoreException(SupplyOrderStatus status)
    : SupplyOrderStatusFargoCoreException(
        FargoErrorCodes.SupplyOrderNotDraft,
        $"Only a draft order can be placed (current status: {status}).",
        status);

/// <summary>A receipt against an order that is not placed or received.</summary>
public sealed class SupplyOrderNotReceivableFargoCoreException(SupplyOrderStatus status)
    : SupplyOrderStatusFargoCoreException(
        FargoErrorCodes.SupplyOrderNotReceivable,
        $"Cannot receive against an order with status {status}.",
        status);

/// <summary>An order cancelled after it was received, closed or cancelled.</summary>
public sealed class SupplyOrderNotCancellableFargoCoreException(SupplyOrderStatus status)
    : SupplyOrderStatusFargoCoreException(
        FargoErrorCodes.SupplyOrderNotCancellable,
        $"An order with status {status} cannot be cancelled.",
        status);

/// <summary>An order closed before anything was received.</summary>
public sealed class SupplyOrderNotClosableFargoCoreException(SupplyOrderStatus status)
    : SupplyOrderStatusFargoCoreException(
        FargoErrorCodes.SupplyOrderNotClosable,
        $"An order with status {status} cannot be closed.",
        status);

/// <summary>An order changed in a status that no longer allows changes.</summary>
public sealed class SupplyOrderNotEditableFargoCoreException(SupplyOrderStatus status)
    : SupplyOrderStatusFargoCoreException(
        FargoErrorCodes.SupplyOrderNotEditable,
        $"The order cannot be modified in status {status}.",
        status);
