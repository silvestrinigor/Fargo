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

            The item stays where it is; only its status changes back to active, so it
            counts as stock again. Marking an item that is not lost found does nothing.
            Requires the "mark item lost" permission.

            Examples:
              fargo item found 22222222-2222-2222-2222-222222222222
            """)
    {
        var guidArgument = new Argument<Guid>("guid")
        {
            Description = "The item GUID."
        };

        Add(guidArgument);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var guid = parseResult.GetValue(guidArgument);

            await client.V1.Items[guid].Lost.PutAsync(
                new ItemSetLostDto { IsLost = false },
                cancellationToken: cancellationToken);

            StatusWriter.Success("Item marked found.", ("GUID", guid.ToString()));

            return 0;
        });
    }
}
