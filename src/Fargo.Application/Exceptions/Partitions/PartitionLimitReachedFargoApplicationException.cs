using Fargo.Application.Common.Exceptions;
using Fargo.Core.Common;

namespace Fargo.Application.Exceptions.Partitions;

/// <summary>
/// A partition create refused because the system already holds the maximum number of partitions.
/// </summary>
public sealed class PartitionLimitReachedFargoApplicationException(int max)
    : FargoApplicationException(
        FargoErrorCodes.PartitionLimitReached,
        $"The maximum number of partitions ({max}) has been reached.",
        FargoErrorType.InvalidOperation)
{
    public int Max { get; } = max;
}
