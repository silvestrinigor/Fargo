using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

public sealed class ListArticleItemEventsCommand : Command
{
    public ListArticleItemEventsCommand(FargoApiClient client)
        : base("list", """
            List item events as a table.

            Item events record stock changes for event-tracked articles - for
            example a movement of a quantity between containers. Results can be
            filtered by article, event type, actor, and time period. Requires the
            "read article item events" permission; only events whose article you can
            access are returned.

            By default the list is paged interactively: a page of entries is shown
            and you can press 'n' for the next page, 'p' for the previous page, or
            'q' to quit (press Enter after the key). Passing --page or --limit
            switches to a single, non-interactive fetch of exactly that page.

            Examples:
              fargo item event list
              fargo item event list --article 11111111-1111-1111-1111-111111111111
              fargo item event list --actor 22222222-2222-2222-2222-222222222222
              fargo item event list --from 2026-01-01T00:00:00Z --to 2026-02-01T00:00:00Z
              fargo item event list --sort -occurredat
              fargo item event list --page 1 --limit 50
            """)
    {
        var articleOption = new Option<Guid?>("--article")
        {
            Description = "Only show events for this event-tracked article GUID."
        };

        var actorOption = new Option<Guid?>("--actor")
        {
            Description = "Only show events caused by this actor GUID. Events keep the actor GUID after the actor is deleted."
        };

        var typeOption = new Option<int?>("--type")
        {
            Description = "Only show events of this type (1 = moved, 2 = added, 3 = removed, 4 = opening balance, 5 = lost, 6 = found, 8 = consumed, 9 = produced)."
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
            Description = "Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, articleitemeventtype, articleguid. Default: occurredat."
        };

        Add(articleOption);

        Add(typeOption);

        Add(actorOption);

        Add(fromOption);

        Add(toOption);

        Add(pageOption);

        Add(limitOption);

        Add(sortOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var article = parseResult.GetValue(articleOption);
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
                    var result = await client.V1.ArticleItemEvents.GetAsync(request =>
                    {
                        request.QueryParameters.Page = p;
                        request.QueryParameters.Limit = l;

                        if (!string.IsNullOrWhiteSpace(sort))
                        {
                            request.QueryParameters.Sort = sort;
                        }

                        if (article.HasValue)
                        {
                            request.QueryParameters.ArticleGuid = article.Value;
                        }

                        if (actor.HasValue)
                        {
                            request.QueryParameters.ActorGuid = actor.Value;
                        }

                        if (type.HasValue)
                        {
                            request.QueryParameters.EventType = type.Value;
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
                        : new PageData<ArticleItemEventDto>(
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

    private static void Render(IReadOnlyList<ArticleItemEventDto> items)
    {
        new TableWriter<ArticleItemEventDto>()
            .Column("GUID", e => e.Guid?.ToString())
            .Column("ARTICLE", e => e.ArticleGuid?.ToString())
            .Column("ACTOR", e => e.ActorGuid?.ToString())
            .Column("TYPE", e => EnumFormatting.Format<ArticleItemEventType>(e.EventType))
            .Column("ITEM", e => e.ItemGuid?.ToString())
            .Column("QUANTITY", e => e.Quantity?.Double?.ToString())
            .Column("FROM", e => e.FromItemContainerGuid?.ToString())
            .Column("TO", e => e.ToItemContainerGuid?.ToString())
            .Column("OCCURRED AT", e => e.OccurredAt?.ToString("u"))
            .Column("COMPACTED", e => e.Compaction is { } c
                ? $"{c.CompactedEventCount} events before {c.CompactedThrough:u}"
                : null)
            .EmptyMessage("No item events found.")
            .Write(items);
    }
}
