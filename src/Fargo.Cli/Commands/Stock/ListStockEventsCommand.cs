using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Stock;

public sealed class ListStockEventsCommand : Command
{
    public ListStockEventsCommand(FargoApiClient client)
        : base("list", """
            List stock events as a table.

            Stock events (StockAdded, StockRemoved, StockMovedTo, StockMovedFrom,
            StockLost, StockFound, StockConsumed, StockProduced, StockOpeningBalance)
            belong to a container: CONTAINER is the container, with the ARTICLE, the
            QUANTITY and the EFFECT on the container's own stock. A move is a
            StockMovedTo of the origin and a StockMovedFrom of the destination with one
            CORRELATION; filter by it to see the events of one operation you can access.
            An entity item counts as a quantity of 1. Record stock with
            'fargo stock add', 'remove', 'move', 'lost', 'found', 'assemble' and
            'disassemble'.

            The events belong to their container and are deleted with it, so there is no
            deletion event. Results can be filtered by container, article, correlation,
            event type, actor, and time period. Requires the "read item events"
            permission; only events of containers you can access are returned.

            By default the list is paged interactively: a page of entries is shown
            and you can press 'n' for the next page, 'p' for the previous page, or
            'q' to quit (press Enter after the key). Passing --page or --limit
            switches to a single, non-interactive fetch of exactly that page.

            Examples:
              fargo stock list
              fargo stock list --container 22222222-2222-2222-2222-222222222222
              fargo stock list --article 11111111-1111-1111-1111-111111111111
              fargo stock list --correlation 33333333-3333-3333-3333-333333333333
              fargo stock list --type 1 --from 2026-03-01T00:00:00Z
              fargo stock list --sort -occurredat --limit 20
            """)
    {
        var containerOption = new Option<Guid?>("--container")
        {
            Description = "Only show events of this container GUID."
        };

        var articleOption = new Option<Guid?>("--article")
        {
            Description = "Only show events of this article GUID."
        };

        var correlationOption = new Option<Guid?>("--correlation")
        {
            Description = "Only show the events of one operation: the halves of a stock move, or a kit assembly."
        };

        var typeOption = new Option<int?>("--type")
        {
            Description = "Only show events of this type id (see 'fargo metadata stock-event-types')."
        };

        var actorOption = new Option<Guid?>("--actor")
        {
            Description = "Only show events caused by this actor GUID. Opening balances are caused by the system actor."
        };

        var fromOption = new Option<DateTimeOffset?>("--from")
        {
            Description = "Only show events at or after this instant (ISO 8601 UTC)."
        };

        var toOption = new Option<DateTimeOffset?>("--to")
        {
            Description = "Only show events at or before this instant (ISO 8601 UTC)."
        };

        var pageOption = new Option<int?>("--page")
        {
            Description = "Page number to retrieve (starts at 1). Disables interactive paging."
        };

        var limitOption = new Option<int?>("--limit")
        {
            Description = "Maximum number of events per page. Disables interactive paging."
        };

        var sortOption = new Option<string?>("--sort")
        {
            Description = "Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, stockeventtype, containerguid. Default: occurredat."
        };

        Add(containerOption);

        Add(articleOption);

        Add(correlationOption);

        Add(typeOption);

        Add(actorOption);

        Add(fromOption);

        Add(toOption);

        Add(pageOption);

        Add(limitOption);

        Add(sortOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var container = parseResult.GetValue(containerOption);
            var article = parseResult.GetValue(articleOption);
            var correlation = parseResult.GetValue(correlationOption);
            var type = parseResult.GetValue(typeOption);
            var actor = parseResult.GetValue(actorOption);
            var from = parseResult.GetValue(fromOption);
            var to = parseResult.GetValue(toOption);
            var page = parseResult.GetValue(pageOption);
            var limit = parseResult.GetValue(limitOption);
            var sort = parseResult.GetValue(sortOption);

            await PagedListView.RunAsync(
                page,
                limit,
                fetch: async (p, l) =>
                {
                    var result = await client.V1.StockEvents.GetAsync(request =>
                    {
                        request.QueryParameters.Page = p;
                        request.QueryParameters.Limit = l;

                        if (!string.IsNullOrWhiteSpace(sort))
                        {
                            request.QueryParameters.Sort = sort;
                        }

                        if (container.HasValue)
                        {
                            request.QueryParameters.ContainerGuid = container.Value;
                        }

                        if (article.HasValue)
                        {
                            request.QueryParameters.ArticleGuid = article.Value;
                        }

                        if (correlation.HasValue)
                        {
                            request.QueryParameters.CorrelationGuid = correlation.Value;
                        }

                        if (type.HasValue)
                        {
                            request.QueryParameters.EventType = type.Value;
                        }

                        if (actor.HasValue)
                        {
                            request.QueryParameters.ActorGuid = actor.Value;
                        }

                        if (from.HasValue)
                        {
                            request.QueryParameters.PeriodStart = from.Value;
                        }

                        if (to.HasValue)
                        {
                            request.QueryParameters.PeriodEnd = to.Value;
                        }
                    }, cancellationToken);

                    return result is null
                        ? null
                        : new PageData<StockEventDto>(
                            result.Items ?? [],
                            result.TotalCount ?? 0,
                            result.Page ?? p,
                            result.TotalPages ?? 0,
                            result.HasNextPage ?? false,
                            result.HasPreviousPage ?? false,
                            SortDescription.Describe(result.Sort));
                },
                renderer: Render,
                cancellationToken);

            return 0;
        });
    }

    private static void Render(IReadOnlyList<StockEventDto> items)
    {
        new TableWriter<StockEventDto>()
            .Column("GUID", e => e.Guid?.ToString())
            .Column("CONTAINER", e => e.ContainerGuid?.ToString())
            .Column("ARTICLE", e => e.ArticleGuid?.ToString())
            .Column("TYPE", e => EnumFormatting.Format<StockEventType>(e.EventType))
            .Column("QUANTITY", e => e.Quantity?.Double?.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .Column("EFFECT", e => EnumFormatting.Format<StockEffect>(e.StockEffect))
            .Column("CORRELATION", e => e.CorrelationGuid?.ToString())
            .Column("OCCURRED AT", e => e.OccurredAt?.ToString("u"))
            .Column("ACTOR", e => e.ActorGuid?.ToString())
            .EmptyMessage("No stock events found.")
            .Write(items);
    }
}
