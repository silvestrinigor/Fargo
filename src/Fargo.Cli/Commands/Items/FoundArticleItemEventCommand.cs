using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

public sealed class FoundArticleItemEventCommand : Command
{
    public FoundArticleItemEventCommand(FargoApiClient client)
        : base("found", """
            Record a found event: a quantity of lost stock of an event-tracked article
            that was found, entering a container. It is the opposite of 'item event lost'.

            --container is required. With --enforce-max-mass and --enforce-max-volume the
            event is refused when the container would exceed its maximum mass or volume.
            Requires the "mark item lost" permission. Prints the recorded event's GUID.

            Example:
              fargo item event found --article 11111111-1111-1111-1111-111111111111 --quantity 100 --container 22222222-2222-2222-2222-222222222222
            """)
    {
        var articleOption = new Option<Guid?>("--article")
        {
            Description = "GUID of the event-tracked article.",
            Required = true
        };

        var quantityOption = new Option<double?>("--quantity")
        {
            Description = "The strictly positive quantity found.",
            Required = true
        };

        var containerOption = new Option<Guid?>("--container")
        {
            Description = "GUID of the container the quantity was found in.",
            Required = true
        };

        var atOption = new Option<DateTimeOffset?>("--at")
        {
            Description = "Instant (ISO 8601 UTC) at which the stock was found. Defaults to now."
        };

        Add(articleOption);

        Add(quantityOption);

        Add(containerOption);
        var idempotencyKey = new IdempotencyKeyOption();

        Add(atOption);

        var enforceMaxMassOption = EnforceMaxMassOption.Create();
        Add(enforceMaxMassOption);

        var enforceMaxVolumeOption = EnforceMaxVolumeOption.Create();
        Add(enforceMaxVolumeOption);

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
                EventType = (int)ArticleItemEventType.Found,
                Quantity = new Scalar { Double = quantity },
                ItemContainerGuid = container,
                OccurredAt = at,
                EnforceMaxMass = parseResult.GetValue(enforceMaxMassOption),
                EnforceMaxVolume = parseResult.GetValue(enforceMaxVolumeOption)
            };

            var guid = await client.V1.ArticleItemEvents.PostAsync(dto, idempotencyKey.Configure(parseResult), cancellationToken);

            StatusWriter.Success(
                "Item found event recorded.",
                ("Event", guid?.ToString()),
                ("Article", article?.ToString()),
                ("Quantity", quantity?.ToString()),
                ("Container", container?.ToString()));

            return 0;
        });
    }
}
