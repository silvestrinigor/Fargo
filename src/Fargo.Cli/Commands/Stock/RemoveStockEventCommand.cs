using Fargo.Cli.Commands.Items;
using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Stock;

public sealed class RemoveStockEventCommand : Command
{
    public RemoveStockEventCommand(FargoApiClient client)
        : base("remove", """
            Remove stock of an event-tracked article from a container for good (a
            StockRemoved event of the container).

            Event-based stock is not unit-tracked, so you say how much left and from
            where. Lost stock that may come back is recorded with 'fargo stock lost'
            instead. Requires the "create item" permission. Prints the recorded event's
            GUID.

            Example:
              fargo stock remove --article 11111111-1111-1111-1111-111111111111 --quantity 10 --container 22222222-2222-2222-2222-222222222222
            """)
    {
        var options = new StockEventOptions(
            "GUID of the event-tracked article.",
            "The strictly positive quantity removed.",
            "Instant (ISO 8601 UTC) at which the stock was removed. Defaults to now.");
        var containerOption = StockEventOptions.Container("GUID of the container the stock is removed from.");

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

            var guid = await client.V1.StockEvents.Removed.PostAsync(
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
                "Stock removed.",
                ("Event", guid?.ToString()),
                ("Article", article?.ToString()),
                ("Quantity", quantity?.ToString()),
                ("Container", container?.ToString()));

            return 0;
        });
    }
}
