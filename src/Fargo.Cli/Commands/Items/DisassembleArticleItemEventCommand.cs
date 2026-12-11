using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

public sealed class DisassembleArticleItemEventCommand : Command
{
    public DisassembleArticleItemEventCommand(FargoApiClient client)
        : base("disassemble", """
            Disassemble whole kits of an event-tracked kit or pack, in one container.

            The kit is consumed and its components are produced, all inside --container.
            It records a consumed event for the kit and a produced event for each
            component, and is refused when the container holds too few kits or a
            component article is inactive. Event-based stock is not unit-tracked, so
            --quantity can disassemble many kits at once. With --enforce-max-mass and
            --enforce-max-volume the request is refused when the container would exceed
            its maximum. Requires the "assemble article" permission. An entity-tracked
            kit is disassembled with "fargo item disassemble" instead. Prints the kit's
            consumed event GUID.

            Example:
              fargo item event disassemble --article 11111111-1111-1111-1111-111111111111 --quantity 2 --container 22222222-2222-2222-2222-222222222222
            """)
    {
        var articleOption = new Option<Guid?>("--article")
        {
            Description = "GUID of the event-tracked kit or pack article.",
            Required = true
        };

        var quantityOption = new Option<double?>("--quantity")
        {
            Description = "Number of kits to disassemble.",
            Required = true
        };

        var containerOption = new Option<Guid?>("--container")
        {
            Description = "GUID of the container the operation occurs in.",
            Required = true
        };

        var atOption = new Option<DateTimeOffset?>("--at")
        {
            Description = "Instant (ISO 8601 UTC) at which the kits were disassembled. Defaults to now."
        };

        Add(articleOption);

        Add(quantityOption);

        Add(containerOption);

        Add(atOption);

        var enforceMaxMassOption = EnforceMaxMassOption.Create();
        Add(enforceMaxMassOption);

        var enforceMaxVolumeOption = EnforceMaxVolumeOption.Create();
        Add(enforceMaxVolumeOption);

        var idempotencyKey = new IdempotencyKeyOption();
        Add(idempotencyKey.Option);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var article = parseResult.GetValue(articleOption);
            var quantity = parseResult.GetValue(quantityOption);
            var container = parseResult.GetValue(containerOption);
            var at = parseResult.GetValue(atOption);

            var dto = new ArticleItemEventCreateDto
            {
                ArticleGuid = article!.Value,
                EventType = (int)ArticleItemEventType.Disassembled,
                Quantity = new Scalar { Double = quantity },
                ItemContainerGuid = container,
                OccurredAt = at,
                EnforceMaxMass = parseResult.GetValue(enforceMaxMassOption),
                EnforceMaxVolume = parseResult.GetValue(enforceMaxVolumeOption)
            };

            var guid = await client.V1.ArticleItemEvents.PostAsync(dto, idempotencyKey.Configure(parseResult), cancellationToken);

            StatusWriter.Success(
                "Kits disassembled.",
                ("Consumed event", guid?.ToString()),
                ("Article", article?.ToString()),
                ("Quantity", quantity?.ToString()),
                ("Container", container?.ToString()));

            return 0;
        });
    }
}
