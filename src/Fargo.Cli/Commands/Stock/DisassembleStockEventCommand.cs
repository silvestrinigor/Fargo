using Fargo.Cli.Commands.Items;
using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Stock;

public sealed class DisassembleStockEventCommand : Command
{
    public DisassembleStockEventCommand(FargoApiClient client)
        : base("disassemble", """
            Disassemble whole kits of an event-tracked kit or pack, in one container.

            The kit is consumed and its components are produced, all inside --container:
            a StockConsumed event for the kit and a StockProduced event for each
            component, joined by one correlation. It is refused when the container holds
            too few kits or a component article is inactive. With --enforce-max-mass and
            --enforce-max-volume the request is refused when the container would exceed
            its maximum. Requires the "assemble article" permission. An entity-tracked kit
            is disassembled with 'fargo item disassemble' instead. Prints the correlation
            GUID.

            Example:
              fargo stock disassemble --article 11111111-1111-1111-1111-111111111111 --quantity 2 --container 22222222-2222-2222-2222-222222222222
            """)
    {
        var options = new StockEventOptions(
            "GUID of the event-tracked kit or pack article.",
            "Number of kits to disassemble.",
            "Instant (ISO 8601 UTC) at which the kits were disassembled. Defaults to now.");
        var containerOption = StockEventOptions.Container("GUID of the container the kits are disassembled in.");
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

            var correlation = await client.V1.StockEvents.Disassembled.PostAsync(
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
                "Kits disassembled.",
                ("Correlation", correlation?.ToString()),
                ("Article", article?.ToString()),
                ("Quantity", quantity?.ToString()),
                ("Container", container?.ToString()));

            return 0;
        });
    }
}
