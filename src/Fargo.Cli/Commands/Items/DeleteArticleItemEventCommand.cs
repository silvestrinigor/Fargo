using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

public sealed class DeleteArticleItemEventCommand : Command
{
    public DeleteArticleItemEventCommand(FargoApiClient client)
        : base("delete", """
            Record a deletion event: a quantity of an event-tracked article that
            left stock from a container, so the stock is out of the system.

            Event-tracked stock always lives in a container, so --container is
            required. Event-based stock is not unit-tracked, so there is no item GUID to
            delete; you describe how much left and from where. This records that stock
            left. It does not delete an event: events are append-only. Prints the
            recorded event's GUID.

            Example:
              fargo item event delete --article 11111111-1111-1111-1111-111111111111 --quantity 10 --container 22222222-2222-2222-2222-222222222222
            """)
    {
        var articleOption = new Option<Guid?>("--article")
        {
            Description = "GUID of the event-tracked article.",
            Required = true
        };

        var quantityOption = new Option<double?>("--quantity")
        {
            Description = "The strictly positive quantity deleted.",
            Required = true
        };

        var containerOption = new Option<Guid?>("--container")
        {
            Description = "GUID of the container the quantity was deleted from.",
            Required = true
        };

        var atOption = new Option<DateTimeOffset?>("--at")
        {
            Description = "Instant (ISO 8601 UTC) at which the deletion occurred. Defaults to now."
        };

        Add(articleOption);
        Add(quantityOption);
        Add(containerOption);
        var idempotencyKey = new IdempotencyKeyOption();

        Add(atOption);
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
                EventType = (int)ArticleItemEventType.Deletion,
                Quantity = new Scalar { Double = quantity },
                ItemContainerGuid = container,
                OccurredAt = at
            };

            var guid = await client.V1.ArticleItemEvents.PostAsync(dto, idempotencyKey.Configure(parseResult), cancellationToken);

            StatusWriter.Success(
                "Item deletion event recorded.",
                ("Event", guid?.ToString()),
                ("Article", article?.ToString()),
                ("Quantity", quantity?.ToString()),
                ("Container", container?.ToString()));

            return 0;
        });
    }
}
