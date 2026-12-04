using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

public sealed class CreateArticleItemEventCommand : Command
{
    public CreateArticleItemEventCommand(FargoApiClient client)
        : base("create", """
            Record a creation event: a quantity of an event-tracked article that
            entered stock inside a container.

            Event-tracked stock always lives in a container, so --container is
            required. Event-based stock is not unit-tracked, so a single event can
            create many units at once. With --enforce-max-mass the event is refused
            when the container would exceed its maximum mass (quantity times the
            article's mass). Prints the recorded event's GUID.

            Example:
              fargo item event create --article 11111111-1111-1111-1111-111111111111 --quantity 100 --container 22222222-2222-2222-2222-222222222222
            """)
    {
        var articleOption = new Option<Guid?>("--article")
        {
            Description = "GUID of the event-tracked article.",
            Required = true
        };

        var quantityOption = new Option<double?>("--quantity")
        {
            Description = "The strictly positive quantity created.",
            Required = true
        };

        var containerOption = new Option<Guid?>("--container")
        {
            Description = "GUID of the container the quantity was created in.",
            Required = true
        };

        var atOption = new Option<DateTimeOffset?>("--at")
        {
            Description = "Instant (ISO 8601 UTC) at which the creation occurred. Defaults to now."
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
                EventType = (int)ArticleItemEventType.Creation,
                Quantity = new Scalar { Double = quantity },
                ItemContainerGuid = container,
                OccurredAt = at,
                EnforceMaxMass = parseResult.GetValue(enforceMaxMassOption),
                EnforceMaxVolume = parseResult.GetValue(enforceMaxVolumeOption)
            };

            var guid = await client.V1.ArticleItemEvents.PostAsync(dto, idempotencyKey.Configure(parseResult), cancellationToken);

            StatusWriter.Success(
                "Item creation event recorded.",
                ("Event", guid?.ToString()),
                ("Article", article?.ToString()),
                ("Quantity", quantity?.ToString()),
                ("Container", container?.ToString()));

            return 0;
        });
    }
}
