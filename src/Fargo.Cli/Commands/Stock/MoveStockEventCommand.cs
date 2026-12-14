using Fargo.Cli.Commands.Items;
using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Stock;

public sealed class MoveStockEventCommand : Command
{
    public MoveStockEventCommand(FargoApiClient client)
        : base("move", """
            Move stock of an event-tracked article from one container to another, which
            can be nested inside the first.

            The move is two events saved together: a StockMovedTo event of --from and a
            StockMovedFrom event of --to, joined by one correlation. You need access to
            both containers. With --enforce-max-mass and --enforce-max-volume the move is
            refused when --to would exceed its maximum. Requires the "create item"
            permission. Prints the correlation GUID; list both events with
            'fargo stock list --correlation <guid>'.

            Example:
              fargo stock move --article 11111111-1111-1111-1111-111111111111 --quantity 5 --from 22222222-2222-2222-2222-222222222222 --to 33333333-3333-3333-3333-333333333333
            """)
    {
        var options = new StockEventOptions(
            "GUID of the event-tracked article being moved.",
            "The strictly positive quantity moved.",
            "Instant (ISO 8601 UTC) at which the stock was moved. Defaults to now.");
        var fromOption = new Option<Guid?>("--from") { Description = "GUID of the container the stock is moved from.", Required = true };
        var toOption = new Option<Guid?>("--to") { Description = "GUID of the container the stock is moved to.", Required = true };
        var enforceMaxMassOption = EnforceMaxMassOption.Create();
        var enforceMaxVolumeOption = EnforceMaxVolumeOption.Create();

        Add(options.Article);

        Add(options.Quantity);

        Add(fromOption);

        Add(toOption);

        Add(options.At);

        Add(enforceMaxMassOption);

        Add(enforceMaxVolumeOption);

        Add(options.IdempotencyKey.Option);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var article = parseResult.GetValue(options.Article);
            var quantity = parseResult.GetValue(options.Quantity);
            var from = parseResult.GetValue(fromOption);
            var to = parseResult.GetValue(toOption);

            var correlation = await client.V1.StockEvents.Moved.PostAsync(
                new StockMoveDto
                {
                    ArticleGuid = article,
                    FromItemContainerGuid = from,
                    ToItemContainerGuid = to,
                    Quantity = new Scalar { Double = quantity },
                    OccurredAt = parseResult.GetValue(options.At),
                    EnforceMaxMass = parseResult.GetValue(enforceMaxMassOption),
                    EnforceMaxVolume = parseResult.GetValue(enforceMaxVolumeOption),
                },
                options.IdempotencyKey.Configure(parseResult),
                cancellationToken);

            StatusWriter.Success(
                "Stock moved.",
                ("Correlation", correlation?.ToString()),
                ("Article", article?.ToString()),
                ("Quantity", quantity?.ToString()),
                ("From", from?.ToString()),
                ("To", to?.ToString()));

            return 0;
        });
    }
}
