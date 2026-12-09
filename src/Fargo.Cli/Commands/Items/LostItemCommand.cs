using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

public sealed class LostItemCommand : Command
{
    public LostItemCommand(FargoApiClient client)
        : base("lost", """
            Mark an item lost.

            A lost item keeps its container and position but is counted as no stock
            and takes no capacity, so it drops out of inventory, mass and volume. It
            can still be moved, and finding it ('fargo item found') leaves it where it
            is. Marking a lost item lost does nothing. Requires the "mark item lost"
            permission. To record lost stock of an event-tracked article, use
            'item event create' with the lost type.

            Examples:
              fargo item lost 22222222-2222-2222-2222-222222222222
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
                new ItemSetLostDto { IsLost = true },
                cancellationToken: cancellationToken);

            StatusWriter.Success("Item marked lost.", ("GUID", guid.ToString()));

            return 0;
        });
    }
}
