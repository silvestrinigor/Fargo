using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

public sealed class LostStockEventCommand : Command
{
    public LostStockEventCommand(FargoApiClient client)
        : base("lost", """
            Mark stock of an event-tracked article lost in a container (a StockLost event
            of the container). Like a removal it leaves the container's stock, and unlike
            a removal it can come back with 'fargo item event found'.

            Requires the "mark item lost" permission. Prints the recorded event's GUID.

            Example:
              fargo item event lost --article 11111111-1111-1111-1111-111111111111 --quantity 100 --container 22222222-2222-2222-2222-222222222222
            """)
    {
        var options = new StockEventOptions(
            "GUID of the event-tracked article.",
            "The strictly positive quantity lost.",
            "Instant (ISO 8601 UTC) at which the stock was lost. Defaults to now.");
        var containerOption = StockEventOptions.Container("GUID of the container the stock was lost in.");

        Add(options.Article);

        Add(options.Quantity);

        Add(containerOption);

        Add(options.At);

        Add(options.IdempotencyKey.Option);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var article = parseResult.GetValue(options.Article);
            var quantity = parseResult.GetValue(options.Quantity);
            var container = parseResult.GetValue(containerOption);

            var guid = await client.V1.ItemEvents.Lost.PostAsync(
                new StockDecreaseDto
                {
                    ArticleGuid = article,
                    ItemContainerGuid = container,
                    Quantity = new Scalar { Double = quantity },
                    OccurredAt = parseResult.GetValue(options.At),
                },
                options.IdempotencyKey.Configure(parseResult),
                cancellationToken);

            StatusWriter.Success(
                "Stock marked lost.",
                ("Event", guid?.ToString()),
                ("Article", article?.ToString()),
                ("Quantity", quantity?.ToString()),
                ("Container", container?.ToString()));

            return 0;
        });
    }
}
