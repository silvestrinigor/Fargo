using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Users;

public sealed class ListUserEventsCommand : Command
{
    public ListUserEventsCommand(FargoApiClient client)
        : base("events", """
            List user events as a table.

            User events are the history of what happened to users:
            created, edited, activated, deactivated, permissions changed, user groups changed, partitions changed, password reset, or password expiration changed.
            An edit lists the names of the fields that changed, never their values.
            The events belong to their user and are deleted with it, so there is no deletion event.
            Results can be filtered by user, event type, actor, and time period.
            Requires the "read user events" permission; only events of users you
            can access are returned.

            By default the list is paged interactively: a page of entries is shown
            and you can press 'n' for the next page, 'p' for the previous page, or
            'q' to quit (press Enter after the key). Passing --page or --limit
            switches to a single, non-interactive fetch of exactly that page.

            Examples:
              fargo user events
              fargo user events --user 11111111-1111-1111-1111-111111111111
              fargo user events --type 2 --actor 22222222-2222-2222-2222-222222222222
              fargo user events --sort -occurredat --limit 20
            """)
    {
        var userOption = new Option<Guid?>("--user")
        {
            Description = "Only show events of this user GUID."
        };

        var typeOption = new Option<int?>("--type")
        {
            Description = "Only show events of this type id (see 'fargo metadata user-event-types')."
        };

        var actorOption = new Option<Guid?>("--actor")
        {
            Description = "Only show events caused by this actor GUID. Events keep the actor GUID after the actor is deleted."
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
            Description = "Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, usereventtype, userguid. Default: occurredat."
        };

        Add(userOption);

        Add(typeOption);

        Add(actorOption);

        Add(fromOption);

        Add(toOption);

        Add(pageOption);

        Add(limitOption);

        Add(sortOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var user = parseResult.GetValue(userOption);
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
                    var result = await client.V1.UserEvents.GetAsync(request =>
                    {
                        request.QueryParameters.Page = p;
                        request.QueryParameters.Limit = l;

                        if (!string.IsNullOrWhiteSpace(sort))
                        {
                            request.QueryParameters.Sort = sort;
                        }

                        if (user.HasValue)
                        {
                            request.QueryParameters.UserGuid = user.Value;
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
                        : new PageData<UserEventDto>(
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

    private static void Render(IReadOnlyList<UserEventDto> items)
    {
        new TableWriter<UserEventDto>()
            .Column("GUID", e => e.Guid?.ToString())
            .Column("USER", e => e.UserGuid?.ToString())
            .Column("TYPE", e => EnumFormatting.Format<UserEventType>(e.EventType))
            .Column("ACTOR", e => e.ActorGuid?.ToString())
            .Column("OCCURRED AT", e => e.OccurredAt?.ToString("u"))
            .Column("CHANGED FIELDS", e => e.ChangedFields is { Count: > 0 } fields ? string.Join(", ", fields) : null)
            .EmptyMessage("No user events found.")
            .Write(items);
    }
}
