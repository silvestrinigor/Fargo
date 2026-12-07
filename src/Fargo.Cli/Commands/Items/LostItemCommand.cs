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

            A lost item leaves its container, which it remembers, so it is in no
            inventory and takes no capacity. It cannot be moved until it is found
            ('fargo item found'). What is inside a lost container stays inside it.
            A fixed item cannot be marked lost. Marking a lost item lost does nothing.
            Requires the "mark item lost" permission. To record lost stock of an
            event-tracked article, use 'item event create' with the lost type.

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
