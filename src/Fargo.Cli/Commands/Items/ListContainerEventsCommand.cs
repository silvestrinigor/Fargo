using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

public sealed class ListContainerEventsCommand : Command
{
    public ListContainerEventsCommand(FargoApiClient client)
        : base("container-events", """
            List container events as a table.

            Container events are the history of what happened to container items. A
            capacity event is recorded when the mass inside a container, nested
            containers included, moves it into another capacity band against its
            maximum mass: none (below 50%), half (50%), high (80%), critical (90%),
            reached (100%) or exceeded (above 100%). A container without a maximum
            mass records none. The events belong to their container item and are
            deleted with it, so there is no deletion event.
            Results can be filtered by container, event type, actor, and time period.
            Requires the "read container events" permission; only events of container
            items you can access are returned.

            By default the list is paged interactively: a page of entries is shown
            and you can press 'n' for the next page, 'p' for the previous page, or
            'q' to quit (press Enter after the key). Passing --page or --limit
            switches to a single, non-interactive fetch of exactly that page.

            Examples:
              fargo item container-events
              fargo item container-events --container 22222222-2222-2222-2222-222222222222
              fargo item container-events --type 1 --from 2026-03-01T00:00:00Z
              fargo item container-events --sort -occurredat --limit 20
            """)
    {
        var containerOption = new Option<Guid?>("--container")
        {
            Description = "Only show events of this container item GUID."
        };

        var typeOption = new Option<int?>("--type")
        {
            Description = "Only show events of this type id (see 'fargo metadata container-event-types')."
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
            Description = "Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, containereventtype, containerguid. Default: occurredat."
        };

        Add(containerOption);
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
                    var result = await client.V1.ContainerEvents.GetAsync(request =>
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
                        : new PageData<ContainerEventDto>(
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

    private static void Render(IReadOnlyList<ContainerEventDto> items)
    {
        new TableWriter<ContainerEventDto>()
            .Column("GUID", e => e.Guid?.ToString())
            .Column("CONTAINER", e => e.ContainerGuid?.ToString())
            .Column("TYPE", e => EnumFormatting.Format<ContainerEventType>(e.EventType))
            .Column("FROM", e => EnumFormatting.Format<CapacityBand>(e.PreviousBand))
            .Column("TO", e => EnumFormatting.Format<CapacityBand>(e.NewBand))
            .Column("USED", e => ItemUsageCommand.FormatMass(e.UsedMass))
            .Column("MAX", e => ItemUsageCommand.FormatMass(e.MaxMass))
            .Column("OCCURRED AT", e => e.OccurredAt?.ToString("u"))
            .EmptyMessage("No container events found.")
            .Write(items);
    }
}