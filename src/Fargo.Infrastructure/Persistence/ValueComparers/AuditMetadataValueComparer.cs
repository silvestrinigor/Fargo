using Fargo.Core.Audits;
using Fargo.Infrastructure.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Fargo.Infrastructure.Persistence.ValueComparers;

/// <summary>
/// <see cref="AuditMetadata"/> is a mutable reference type, so EF Core needs a snapshot and a value comparison to
/// notice an in-place change. Both go through the stored JSON form.
/// </summary>
public sealed class AuditMetadataValueComparer : ValueComparer<AuditMetadata>
{
    public AuditMetadataValueComparer()
        : base(
            (left, right) => ReferenceEquals(left, right)
                || (left != null && right != null && AuditMetadataJson.Serialize(left) == AuditMetadataJson.Serialize(right)),
            metadata => metadata == null ? 0 : AuditMetadataJson.Serialize(metadata).GetHashCode(),
            metadata => metadata == null ? null! : AuditMetadataJson.Deserialize(AuditMetadataJson.Serialize(metadata)))
    {
    }
}
