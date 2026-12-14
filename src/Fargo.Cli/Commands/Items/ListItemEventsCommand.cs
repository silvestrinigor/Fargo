using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

public sealed class ListItemEventsCommand : Command
{
    public ListItemEventsCommand(FargoApiClient client)
        : base("item-events", """
            List item events as a table.

            Item events are the history of items and the stock of containers.

            The history of an item: created, moved, lost and found events record the
            item entering or leaving a container (FROM and TO). An expired event is
            recorded when the shelf life of the item ends. A capacity event is recorded
            when the mass inside a container, nested containers included, moves it into
            another capacity band against its maximum mass: none (below 50%), half
            (50%), high (80%), critical (90%), reached (100%) or exceeded (above 100%).
            A partitions changed event is recorded when the partitions of an item change.

            Stock events (StockAdded, StockRemoved, StockMovedTo, StockMovedFrom,
            StockLost, StockFound, StockConsumed, StockProduced, StockOpeningBalance)
            belong to a container: ITEM is the container, with the ARTICLE, the QUANTITY
            and the EFFECT on the container's own stock. A move is a StockMovedTo of the
            origin and a StockMovedFrom of the destination with one CORRELATION; filter
            by it to see the events of one operation you can access. Record stock with
            'fargo item event'.

            The events belong to their item and are deleted with it, so there is no
            deletion event. Results can be filtered by item, article, correlation, event
            type, actor, and time period. Requires the "read item events" permission;
            only events of items you can access are returned.

            By default the list is paged interactively: a page of entries is shown
            and you can press 'n' for the next page, 'p' for the previous page, or
            'q' to quit (press Enter after the key). Passing --page or --limit
            switches to a single, non-interactive fetch of exactly that page.

            Examples:
              fargo item item-events
              fargo item item-events --item 22222222-2222-2222-2222-222222222222
              fargo item item-events --article 11111111-1111-1111-1111-111111111111
              fargo item item-events --correlation 33333333-3333-3333-3333-333333333333
              fargo item item-events --type 1 --from 2026-03-01T00:00:00Z
              fargo item item-events --sort -occurredat --limit 20
            """)
    {
        var itemOption = new Option<Guid?>("--item")
        {
            Description = "Only show events of this item GUID."
        };

        var articleOption = new Option<Guid?>("--article")
        {
            Description = "Only show stock events of this article GUID."
        };

        var correlationOption = new Option<Guid?>("--correlation")
        {
            Description = "Only show the events of one operation: the halves of a stock move, or a kit assembly."
        };

        var typeOption = new Option<int?>("--type")
        {
            Description = "Only show events of this type id (see 'fargo metadata item-event-types')."
        };

        var actorOption = new Option<Guid?>("--actor")
        {
            Description = "Only show events caused by this actor GUID. Capacity events are caused by the system actor."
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
            Description = "Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, itemeventtype, itemguid. Default: occurredat."
        };

        Add(itemOption);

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
            var item = parseResult.GetValue(itemOption);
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
                    var result = await client.V1.ItemEvents.GetAsync(request =>
                    {
                        request.QueryParameters.Page = p;
                        request.QueryParameters.Limit = l;

                        if (!string.IsNullOrWhiteSpace(sort))
                        {
                            request.QueryParameters.Sort = sort;
                        }

                        if (item.HasValue)
                        {
                            request.QueryParameters.ItemGuid = item.Value;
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
                        : new PageData<ItemEventDto>(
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

    private static void Render(IReadOnlyList<ItemEventDto> items)
    {
        new TableWriter<ItemEventDto>()
            .Column("GUID", e => e.Guid?.ToString())
            .Column("ITEM", e => e.ItemGuid?.ToString())
            .Column("TYPE", e => EnumFormatting.Format<ItemEventType>(e.EventType))
            .Column("FROM", e => e.PreviousBand is not null
                ? EnumFormatting.Format<CapacityBand>(e.PreviousBand)
                : e.FromItemContainerGuid?.ToString())
            .Column("TO", e => e.NewBand is not null
                ? EnumFormatting.Format<CapacityBand>(e.NewBand)
                : e.ToItemContainerGuid?.ToString())
            .Column("ARTICLE", e => e.ArticleGuid?.ToString())
            .Column("QUANTITY", e => e.Quantity?.Double?.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .Column("EFFECT", e => EnumFormatting.Format<StockEffect>(e.StockEffect))
            .Column("CORRELATION", e => e.CorrelationGuid?.ToString())
            .Column("USED", e => ItemUsageCommand.FormatMass(e.UsedMass))
            .Column("MAX", e => ItemUsageCommand.FormatMass(e.MaxMass))
            .Column("OCCURRED AT", e => e.OccurredAt?.ToString("u"))
            .EmptyMessage("No item events found.")
            .Write(items);
    }
}
