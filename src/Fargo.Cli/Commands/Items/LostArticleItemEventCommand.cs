using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

public sealed class LostArticleItemEventCommand : Command
{
    public LostArticleItemEventCommand(FargoApiClient client)
        : base("lost", """
            Record a lost event: a quantity of an event-tracked article that cannot be
            found, leaving the container it was in. Like a removal it leaves the stock of
            the container, and unlike a removal it can come back with 'item event found'.

            --container is required. Requires the "mark item lost" permission. Prints the
            recorded event's GUID.

            Example:
              fargo item event lost --article 11111111-1111-1111-1111-111111111111 --quantity 100 --container 22222222-2222-2222-2222-222222222222
            """)
    {
        var articleOption = new Option<Guid?>("--article")
        {
            Description = "GUID of the event-tracked article.",
            Required = true
        };

        var quantityOption = new Option<double?>("--quantity")
        {
            Description = "The strictly positive quantity lost.",
            Required = true
        };

        var containerOption = new Option<Guid?>("--container")
        {
            Description = "GUID of the container the quantity was lost from.",
            Required = true
        };

        var atOption = new Option<DateTimeOffset?>("--at")
        {
            Description = "Instant (ISO 8601 UTC) at which the stock was lost. Defaults to now."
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
                EventType = (int)ArticleItemEventType.Lost,
                Quantity = new Scalar { Double = quantity },
                ItemContainerGuid = container,
                OccurredAt = at
            };

            var guid = await client.V1.ArticleItemEvents.PostAsync(dto, idempotencyKey.Configure(parseResult), cancellationToken);

            StatusWriter.Success(
                "Item lost event recorded.",
                ("Event", guid?.ToString()),
                ("Article", article?.ToString()),
                ("Quantity", quantity?.ToString()),
                ("Container", container?.ToString()));

            return 0;
        });
    }
}
