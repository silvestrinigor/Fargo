namespace Fargo.Core.Entities.Actors;

/// <summary>
/// How much a partition access grants: read-only, or read and write.
/// </summary>
/// <remarks>
/// Stored in the database and in the <c>partition_access_types</c> reference table, so the values are append-only.
/// Editing an entity needs <see cref="ReadAndWrite"/> access to one of its partitions; reading needs at least
/// <see cref="Read"/>.
/// </remarks>
public enum PartitionAccessType
{
    Read = 1,

    ReadAndWrite = 2,
}
