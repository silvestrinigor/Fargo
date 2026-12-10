using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Audits;

public sealed class ListAuditLogsCommand : Command
{
    public ListAuditLogsCommand(FargoApiClient client)
        : base("list", """
            List audit log entries as a table, newest first.

            Each row shows who (actor) executed which command, and when. Audit logs
            belong to the actor that executed the command and are deleted with it.
            Requires the "read audit logs" permission.

            By default the list is paged interactively: a page of entries is shown
            and you can press 'n' for the next page, 'p' for the previous page, or
            'q' to quit (press Enter after the key). Passing --page or --limit
            switches to a single, non-interactive fetch of exactly that page.

            Examples:
              fargo audit list
              fargo audit list --sort occurredat
              fargo audit list --actor 11111111-1111-1111-1111-111111111111 --source 1
              fargo audit list --page 2
              fargo audit list --page 1 --limit 50
            """)
    {
        var pageOption = new Option<int?>("--page")
        {
            Description = "Page number to retrieve (starts at 1). Disables interactive paging."
        };

        var limitOption = new Option<int?>("--limit")
        {
            Description = "Maximum number of audit entries per page. Disables interactive paging."
        };

        var actorOption = new Option<Guid?>("--actor")
        {
            Description = "Only show audit logs of this actor GUID."
        };

        var actorTypeOption = new Option<int?>("--actor-type")
        {
            Description = "Only show audit logs of actors of this type (1 = user, 2 = service account)."
        };

        var typeOption = new Option<int?>("--type")
        {
            Description = "Only show audit logs of this audit log type id (one per command; see 'fargo metadata audit-log-types')."
        };

        var sourceOption = new Option<int?>("--source")
        {
            Description = "Only show audit logs from this source type id (see 'fargo metadata audit-source-types')."
        };

        var sortOption = new Option<string?>("--sort")
        {
            Description = "Sort field, optionally prefixed with '-' for descending (e.g. occurredat, -actorguid). Fields: occurredat, actorguid, auditlogtype. Default: -occurredat."
        };

        Add(pageOption);

        Add(limitOption);

        Add(sortOption);

        Add(actorOption);

        Add(actorTypeOption);

        Add(typeOption);

        Add(sourceOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var page = parseResult.GetValue(pageOption);
            var limit = parseResult.GetValue(limitOption);
            var sort = parseResult.GetValue(sortOption);
            var actor = parseResult.GetValue(actorOption);
            var actorType = parseResult.GetValue(actorTypeOption);
            var type = parseResult.GetValue(typeOption);
            var source = parseResult.GetValue(sourceOption);

            await PagedListView.RunAsync(
                page,
                limit,
                fetch: async (p, l) =>
                {
                    var result = await client.V1.AuditLogs.GetAsync(request =>
                    {
                        request.QueryParameters.Page = p;
                        request.QueryParameters.Limit = l;

                        if (!string.IsNullOrWhiteSpace(sort))
                        {
                            request.QueryParameters.Sort = sort;
                        }

                        if (actor.HasValue)
                        {
                            request.QueryParameters.ActorGuid = actor.Value;
                        }

                        if (actorType.HasValue)
                        {
                            request.QueryParameters.ActorType = actorType.Value;
                        }

                        if (type.HasValue)
                        {
                            request.QueryParameters.AuditLogType = type.Value;
                        }

                        if (source.HasValue)
                        {
                            request.QueryParameters.SourceType = source.Value;
                        }
                    }, cancellationToken);

                    return result is null
                        ? null
                        : new PageData<AuditLogDto>(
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

    private static void Render(IReadOnlyList<AuditLogDto> items)
    {
        new TableWriter<AuditLogDto>()
            .Column("GUID", a => a.Guid?.ToString())
            .Column("ACTOR", a => a.ActorGuid?.ToString())
            .Column("TYPE", a => EnumFormatting.Format<AuditLogType>(a.AuditLogType))
            .Column("SOURCE", a => EnumFormatting.Format<AuditSourceType>(a.SourceType))
            .Column("IP", a => a.IpAddress)
            .Column("OCCURRED AT", a => a.OccurredAt?.ToString("u"))
            .EmptyMessage("No audit logs found.")
            .Write(items);
    }
}
