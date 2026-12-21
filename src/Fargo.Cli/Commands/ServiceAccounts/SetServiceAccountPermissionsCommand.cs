using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.ServiceAccounts;

public sealed class SetServiceAccountPermissionsCommand : Command
{
    public SetServiceAccountPermissionsCommand(FargoApiClient client)
        : base("set-permissions", """
            Grant, deny and clear permissions of a service account.

            Permissions are numeric ActionType codes (space-separated). Granting and
            denying both create an explicit record; clearing removes it. This is a
            separate operation from update and requires the ChangeServiceAccountPermissions
            permission. You must hold every permission you change. You cannot change your
            own permissions.

            Examples:
              fargo service-account set-permissions 00000000-0000-0000-0000-000000000010 --grant 4 6
              fargo service-account set-permissions 00000000-0000-0000-0000-000000000010 --grant 4 --deny 2 --remove 3
            """)
    {
        var guidArgument = new Argument<Guid>("guid")
        {
            Description = "The a service account GUID."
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

            await client.V1.ServiceAccounts[guid].Permissions.PutAsync(dto, cancellationToken: cancellationToken);

            StatusWriter.Success("Service account permissions updated.", ("GUID", guid.ToString()));

            return 0;
        });
    }

    private static List<int?>? ToIntList(int[]? values)
        => values is { Length: > 0 } ? [.. values.Select(v => (int?)v)] : null;
}
