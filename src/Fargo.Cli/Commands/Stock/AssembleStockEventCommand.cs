using Fargo.Cli.Commands.Items;
using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Stock;

public sealed class AssembleStockEventCommand : Command
{
    public AssembleStockEventCommand(FargoApiClient client)
        : base("assemble", """
            Assemble whole kits of an event-tracked kit or pack, in one container.

            The components are consumed and the kit is produced, all inside --container:
            a StockConsumed event for each component and a StockProduced event for the
            kit, joined by one correlation. It is refused when the container holds too
            little of a component. Event-based stock is not unit-tracked, so --quantity can
            assemble many kits at once. With --enforce-max-mass and --enforce-max-volume
            the request is refused when the container would exceed its maximum. Requires
            the "assemble article" permission. An entity-tracked kit is assembled with
            'fargo item assemble' instead. Prints the correlation GUID.

            Example:
              fargo stock assemble --article 11111111-1111-1111-1111-111111111111 --quantity 5 --container 22222222-2222-2222-2222-222222222222
            """)
    {
        var options = new StockEventOptions(
            "GUID of the event-tracked kit or pack article.",
            "Number of kits to assemble.",
            "Instant (ISO 8601 UTC) at which the kits were assembled. Defaults to now.");
        var containerOption = StockEventOptions.Container("GUID of the container the kits are assembled in.");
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

            var correlation = await client.V1.StockEvents.Assembled.PostAsync(
                new StockAssemblyDto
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
                "Kits assembled.",
                ("Correlation", correlation?.ToString()),
                ("Article", article?.ToString()),
                ("Quantity", quantity?.ToString()),
                ("Container", container?.ToString()));

            return 0;
        });
    }
}
