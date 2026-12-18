using Fargo.Application.Common.Exceptions;
using Fargo.Core.Common;

namespace Fargo.Application.Exceptions.Items;

/// <summary>
/// An item production date later than now.
/// </summary>
public sealed class ItemProducedAtInFutureFargoApplicationException(DateTimeOffset producedAt)
    : FargoApplicationException(
        FargoErrorCodes.ItemProducedAtInFuture,
        $"The production date {producedAt:O} is in the future.",
        FargoErrorType.InvalidOperation)
{
    public DateTimeOffset ProducedAt { get; } = producedAt;
}
