using Fargo.Cli.Commands;
using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.UserGroups;

public sealed class SetUserGroupPartitionsCommand : Command
{
    public SetUserGroupPartitionsCommand(FargoApiClient client)
        : base("set-partitions", """
            Change the partitions of a user group.

            Membership is the partitions it belongs to; access is the partitions it may
            reach, each with a Read or ReadAndWrite access type and as a grant or an
            explicit deny. A deny overrides access inherited from a parent group. This is
            a separate operation from update and requires the ChangeUserGroupPartitions
            permission. You need access to every partition you touch.

            Examples:
              fargo user-group set-partitions 00000000-0000-0000-0000-000000000003 --grant-write 00000000-0000-0000-0000-000000000002
              fargo user-group set-partitions 00000000-0000-0000-0000-000000000003 --grant-read 00000000-0000-0000-0000-000000000002 --deny-access 00000000-0000-0000-0000-000000000005
            """)
    {
        var guidArgument = new Argument<Guid>("guid")
        {
            Description = "The a user group GUID."
        };

        var addMembershipsOption = new Option<Guid[]?>("--add-memberships")
        {
            Description = "Partition GUIDs to add to the membership (space-separated).",
            AllowMultipleArgumentsPerToken = true
        };

        var removeMembershipsOption = new Option<Guid[]?>("--remove-memberships")
        {
            Description = "Partition GUIDs to remove from the membership (space-separated).",
            AllowMultipleArgumentsPerToken = true
        };

        var grantReadOption = new Option<Guid[]?>("--grant-read")
        {
            Description = "Partition GUIDs to grant read-only access to (space-separated).",
            AllowMultipleArgumentsPerToken = true
        };

        var grantWriteOption = new Option<Guid[]?>("--grant-write")
        {
            Description = "Partition GUIDs to grant read and write access to (space-separated).",
            AllowMultipleArgumentsPerToken = true
        };

        var denyAccessOption = new Option<Guid[]?>("--deny-access")
        {
            Description = "Partition GUIDs to explicitly deny access to (space-separated).",
            AllowMultipleArgumentsPerToken = true
        };

        var removeAccessesOption = new Option<Guid[]?>("--remove-accesses")
        {
            Description = "Partition GUIDs to clear the access record of (space-separated).",
            AllowMultipleArgumentsPerToken = true
        };

        Add(guidArgument);

        Add(addMembershipsOption);

        Add(removeMembershipsOption);

        Add(grantReadOption);

        Add(grantWriteOption);

        Add(denyAccessOption);

        Add(removeAccessesOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var guid = parseResult.GetValue(guidArgument);

            var dto = new PartitionsChangeDto
            {
                PartitionsToAdd = PartitionAccessOptions.ToGuidList(parseResult.GetValue(addMembershipsOption)),
                PartitionsToRemove = PartitionAccessOptions.ToGuidList(parseResult.GetValue(removeMembershipsOption)),
                PartitionAccessesToSet = PartitionAccessOptions.ToAccessChanges(
                    parseResult.GetValue(grantReadOption),
                    parseResult.GetValue(grantWriteOption),
                    parseResult.GetValue(denyAccessOption)),
                PartitionAccessesToRemove = PartitionAccessOptions.ToGuidList(parseResult.GetValue(removeAccessesOption))
            };

            await client.V1.UserGroups[guid].Partitions.PutAsync(dto, cancellationToken: cancellationToken);

            StatusWriter.Success("User group partitions updated.", ("GUID", guid.ToString()));

            return 0;
        });
    }
}
