using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

public sealed class FoundItemCommand : Command
{
    public FoundItemCommand(FargoApiClient client)
        : base("found", """
            Mark a lost item found.

            The item goes into the container given with --container, or back into the
            container it was lost from, or stays loose when that container no longer
            exists or is lost itself. The placement is checked like a move: cycles,
            the allowed articles, and with --enforce-max-mass and --enforce-max-volume
            the capacity of the container. Marking an item that is not lost found
            does nothing. Requires the "mark item lost" permission.

            Examples:
              fargo item found 22222222-2222-2222-2222-222222222222
              fargo item found 22222222-2222-2222-2222-222222222222 --container 33333333-3333-3333-3333-333333333333
            """)
    {
        var guidArgument = new Argument<Guid>("guid")
        {
            Description = "The item GUID."
        };

        var containerOption = new Option<Guid?>("--container")
        {
            Description = "GUID of the container to put the item in. Defaults to the container it was lost from."
        };

        Add(guidArgument);
        Add(containerOption);

        var enforceMaxMassOption = EnforceMaxMassOption.Create();
        Add(enforceMaxMassOption);

        var enforceMaxVolumeOption = EnforceMaxVolumeOption.Create();
        Add(enforceMaxVolumeOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var guid = parseResult.GetValue(guidArgument);

            await client.V1.Items[guid].Lost.PutAsync(
                new ItemSetLostDto
                {
                    IsLost = false,
                    ParentItemContainerGuid = parseResult.GetValue(containerOption),
                    EnforceMaxMass = parseResult.GetValue(enforceMaxMassOption),
                    EnforceMaxVolume = parseResult.GetValue(enforceMaxVolumeOption),
                },
                cancellationToken: cancellationToken);

            StatusWriter.Success("Item marked found.", ("GUID", guid.ToString()));

            return 0;
        });
    }
}
