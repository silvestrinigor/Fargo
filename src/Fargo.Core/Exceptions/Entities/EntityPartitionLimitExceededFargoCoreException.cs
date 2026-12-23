using Fargo.Core.Common;

namespace Fargo.Core.Exceptions.Entities;

/// <summary>
/// An entity placed in more partitions than the fixed membership ceiling allows.
/// </summary>
public sealed class EntityPartitionLimitExceededFargoCoreException(int max)
    : FargoCoreException(
        FargoErrorCodes.EntityPartitionLimitExceeded,
        $"An entity cannot belong to more than {max} partitions.",
        FargoErrorType.InvalidOperation)
{
    public int Max { get; } = max;
}
