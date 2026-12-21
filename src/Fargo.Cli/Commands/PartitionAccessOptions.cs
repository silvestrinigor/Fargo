using Fargo.Client.Models;

namespace Fargo.Cli.Commands;

/// <summary>
/// Builds the partition-access part of a <see cref="PartitionsChangeDto"/> from the CLI options shared by the
/// user, user-group and service-account set-partitions commands.
/// </summary>
internal static class PartitionAccessOptions
{
    // Mirrors PartitionAccessType: Read = 1, ReadAndWrite = 2.
    private const int ReadAccessType = 1;
    private const int ReadAndWriteAccessType = 2;

    public static List<Guid?>? ToGuidList(Guid[]? values)
        => values is { Length: > 0 } ? [.. values.Select(v => (Guid?)v)] : null;

    public static List<PartitionAccessChange>? ToAccessChanges(Guid[]? grantRead, Guid[]? grantWrite, Guid[]? deny)
    {
        var changes = new List<PartitionAccessChange>();

        foreach (var guid in grantRead ?? [])
        {
            changes.Add(new PartitionAccessChange { PartitionGuid = guid, AccessType = ReadAccessType, Deny = false });
        }

        foreach (var guid in grantWrite ?? [])
        {
            changes.Add(new PartitionAccessChange { PartitionGuid = guid, AccessType = ReadAndWriteAccessType, Deny = false });
        }

        foreach (var guid in deny ?? [])
        {
            changes.Add(new PartitionAccessChange { PartitionGuid = guid, AccessType = ReadAndWriteAccessType, Deny = true });
        }

        return changes.Count > 0 ? changes : null;
    }
}
