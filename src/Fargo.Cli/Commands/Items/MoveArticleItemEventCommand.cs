using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

public sealed class MoveArticleItemEventCommand : Command
{
    public MoveArticleItemEventCommand(FargoApiClient client)
        : base("move", """
            Record a movement event: a quantity of an event-tracked article moved
            from one container to another.

            Event-tracked stock always lives in a container, so both --from and --to
            are required. To take stock out of a container for good, record a deletion
            event (fargo item event delete). With --enforce-max-mass the movement is
            refused when --to would exceed its maximum mass. Prints the recorded
            event's GUID.

            Example:
              # Transfer 5 units between containers
              fargo item event move --article 11111111-1111-1111-1111-111111111111 --quantity 5 --from 22222222-2222-2222-2222-222222222222 --to 33333333-3333-3333-3333-333333333333
            """)
    {
        var articleOption = new Option<Guid?>("--article")
        {
            Description = "GUID of the event-tracked article being moved.",
            Required = true
        };

        var quantityOption = new Option<double?>("--quantity")
        {
            Description = "The strictly positive quantity moved.",
            Required = true
        };

        var fromOption = new Option<Guid?>("--from")
        {
            Description = "GUID of the container the quantity leaves.",
            Required = true
        };

        var toOption = new Option<Guid?>("--to")
        {
            Description = "GUID of the container the quantity enters.",
            Required = true
        };

        var atOption = new Option<DateTimeOffset?>("--at")
        {
            Description = "Instant (ISO 8601 UTC) at which the movement occurred. Defaults to now."
        };

        Add(articleOption);
        Add(quantityOption);
        Add(fromOption);
        Add(toOption);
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
            var from = parseResult.GetValue(fromOption);
            var to = parseResult.GetValue(toOption);
            var at = parseResult.GetValue(atOption);

            var dto = new ArticleItemEventCreateDto
            {
                ArticleGuid = article!.Value,
                EventType = (int)ArticleItemEventType.Moviment,
                Quantity = new Scalar { Double = quantity },
                FromItemContainerGuid = from,
                ToItemContainerGuid = to,
                OccurredAt = at,
                EnforceMaxMass = parseResult.GetValue(enforceMaxMassOption),
                EnforceMaxVolume = parseResult.GetValue(enforceMaxVolumeOption)
            };

            var guid = await client.V1.ArticleItemEvents.PostAsync(dto, idempotencyKey.Configure(parseResult), cancellationToken);

            StatusWriter.Success(
                "Item movement event recorded.",
                ("Event", guid?.ToString()),
                ("Article", article?.ToString()),
                ("Quantity", quantity?.ToString()),
                ("From", from?.ToString()),
                ("To", to?.ToString()));

            return 0;
        });
    }
}
