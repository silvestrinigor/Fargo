using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.UserGroups;

public sealed class ListUserGroupEventsCommand : Command
{
    public ListUserGroupEventsCommand(FargoApiClient client)
        : base("events", """
            List user group events as a table.

            User group events are the history of what happened to user groups:
            created, edited, activated, deactivated, permissions changed, partitions changed, or parent changed.
            An edit lists the names of the fields that changed, never their values.
            The events belong to their group and are deleted with it, so there is no deletion event.
            Results can be filtered by user group, event type, actor, and time period.
            Requires the "read user group events" permission; only events of user groups you
            can access are returned.

            By default the list is paged interactively: a page of entries is shown
            and you can press 'n' for the next page, 'p' for the previous page, or
            'q' to quit (press Enter after the key). Passing --page or --limit
            switches to a single, non-interactive fetch of exactly that page.

            Examples:
              fargo user-group events
              fargo user-group events --user-group 11111111-1111-1111-1111-111111111111
              fargo user-group events --type 2 --actor 22222222-2222-2222-2222-222222222222
              fargo user-group events --sort -occurredat --limit 20
            """)
    {
        var userGroupOption = new Option<Guid?>("--user-group")
        {
            Description = "Only show events of this user group GUID."
        };

        var typeOption = new Option<int?>("--type")
        {
            Description = "Only show events of this type id (see 'fargo metadata user-group-event-types')."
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
            Description = "Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, usergroupeventtype, usergroupguid. Default: occurredat."
        };

        Add(userGroupOption);

        Add(typeOption);

        Add(actorOption);

        Add(fromOption);

        Add(toOption);

        Add(pageOption);

        Add(limitOption);

        Add(sortOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var userGroup = parseResult.GetValue(userGroupOption);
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
                    var result = await client.V1.UserGroupEvents.GetAsync(request =>
                    {
                        request.QueryParameters.Page = p;
                        request.QueryParameters.Limit = l;

                        if (!string.IsNullOrWhiteSpace(sort))
                        {
                            request.QueryParameters.Sort = sort;
                        }

                        if (userGroup.HasValue)
                        {
                            request.QueryParameters.UserGroupGuid = userGroup.Value;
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
                        : new PageData<UserGroupEventDto>(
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

    private static void Render(IReadOnlyList<UserGroupEventDto> items)
    {
        new TableWriter<UserGroupEventDto>()
            .Column("GUID", e => e.Guid?.ToString())
            .Column("USER GROUP", e => e.UserGroupGuid?.ToString())
            .Column("TYPE", e => EnumFormatting.Format<UserGroupEventType>(e.EventType))
            .Column("ACTOR", e => e.ActorGuid?.ToString())
            .Column("OCCURRED AT", e => e.OccurredAt?.ToString("u"))
            .Column("CHANGED FIELDS", e => e.ChangedFields is { Count: > 0 } fields ? string.Join(", ", fields) : null)
            .EmptyMessage("No user group events found.")
            .Write(items);
    }
}
