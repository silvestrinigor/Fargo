using Fargo.Cli.Commands.Items;
using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Stock;

public sealed class FoundStockEventCommand : Command
{
    public FoundStockEventCommand(FargoApiClient client)
        : base("found", """
            Mark lost stock of an event-tracked article found in a container (a
            StockFound event of the container). It is the opposite of
            'fargo stock lost'.

            With --enforce-max-mass and --enforce-max-volume the event is refused when the
            container would exceed its maximum mass or volume. Requires the "mark item
            lost" permission. Prints the recorded event's GUID.

            Example:
              fargo stock found --article 11111111-1111-1111-1111-111111111111 --quantity 100 --container 22222222-2222-2222-2222-222222222222
            """)
    {
        var options = new StockEventOptions(
            "GUID of the event-tracked article.",
            "The strictly positive quantity found.",
            "Instant (ISO 8601 UTC) at which the stock was found. Defaults to now.");
        var containerOption = StockEventOptions.Container("GUID of the container the stock was found in.");
        var enforceMaxMassOption = EnforceMaxMassOption.Create();
        var enforceMaxVolumeOption = EnforceMaxVolumeOption.Create();

        Add(options.Article);

        Add(options.Quantity);

        Add(containerOption);

        Add(options.At);

        Add(enforceMaxMassOption);

        Add(enforceMaxVolumeOption);

        Add(options.IdempotencyKey.Option);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var article = parseResult.GetValue(options.Article);
            var quantity = parseResult.GetValue(options.Quantity);
            var container = parseResult.GetValue(containerOption);

            var guid = await client.V1.StockEvents.Found.PostAsync(
                new StockIncreaseDto
                {
                    ArticleGuid = article,
                    ItemContainerGuid = container,
                    Quantity = new Scalar { Double = quantity },
                    OccurredAt = parseResult.GetValue(options.At),
                    EnforceMaxMass = parseResult.GetValue(enforceMaxMassOption),
                    EnforceMaxVolume = parseResult.GetValue(enforceMaxVolumeOption),
                },
                options.IdempotencyKey.Configure(parseResult),
                cancellationToken);

            StatusWriter.Success(
                "Stock marked found.",
                ("Event", guid?.ToString()),
                ("Article", article?.ToString()),
                ("Quantity", quantity?.ToString()),
                ("Container", container?.ToString()));

            return 0;
        });
    }
}
