using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Users;

public sealed class SetUserPermissionsCommand : Command
{
    public SetUserPermissionsCommand(FargoApiClient client)
        : base("set-permissions", """
            Grant, deny and clear permissions of a user.

            Permissions are numeric ActionType codes (space-separated). Granting and
            denying both create an explicit record (a deny overrides a permission the
            user inherits from a group); clearing removes the record. This is a separate
            operation from update and requires the ChangeUserPermissions permission. You
            must hold every permission you change. You cannot change your own permissions.

            Examples:
              fargo user set-permissions 00000000-0000-0000-0000-000000000004 --grant 4 6
              fargo user set-permissions 00000000-0000-0000-0000-000000000004 --grant 4 --deny 2 --remove 3
            """)
    {
        var guidArgument = new Argument<Guid>("guid")
        {
            Description = "The a user GUID."
        };

        var grantOption = new Option<int[]?>("--grant")
        {
            Description = "ActionType permission codes to grant (space-separated).",
            AllowMultipleArgumentsPerToken = true
        };

        var denyOption = new Option<int[]?>("--deny")
        {
            Description = "ActionType permission codes to explicitly deny (space-separated).",
            AllowMultipleArgumentsPerToken = true
        };

        var removeOption = new Option<int[]?>("--remove")
        {
            Description = "ActionType permission codes to clear (space-separated).",
            AllowMultipleArgumentsPerToken = true
        };

        Add(guidArgument);

        Add(grantOption);

        Add(denyOption);

        Add(removeOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var guid = parseResult.GetValue(guidArgument);

            var dto = new PermissionsChangeDto
            {
                PermissionsToGrant = ToIntList(parseResult.GetValue(grantOption)),
                PermissionsToDeny = ToIntList(parseResult.GetValue(denyOption)),
                PermissionsToRemove = ToIntList(parseResult.GetValue(removeOption))
            };

            await client.V1.Users[guid].Permissions.PutAsync(dto, cancellationToken: cancellationToken);

            StatusWriter.Success("User permissions updated.", ("GUID", guid.ToString()));

            return 0;
        });
    }

    private static List<int?>? ToIntList(int[]? values)
        => values is { Length: > 0 } ? [.. values.Select(v => (int?)v)] : null;
}
