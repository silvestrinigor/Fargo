using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Assemblies;

public sealed class ListAssembliesCommand : Command
{
    public ListAssembliesCommand(FargoApiClient client)
        : base("list", """
            List assemblies and disassemblies as a table.

            Results can be filtered by article, direction and time period. Requires the
            "read article item events" permission; only assemblies of articles you can
            access are returned.

            By default the list is paged interactively: press 'n' for the next page, 'p'
            for the previous page, or 'q' to quit (press Enter after the key). Passing
            --page or --limit switches to a single, non-interactive fetch of that page.

            Examples:
              fargo assembly list
              fargo assembly list --article 11111111-1111-1111-1111-111111111111
              fargo assembly list --direction 2 --from 2026-01-01T00:00:00Z
              fargo assembly list --sort -occurredat
            """)
    {
        var articleOption = new Option<Guid?>("--article")
        {
            Description = "Only show assemblies of this kit or pack article GUID."
        };

        var directionOption = new Option<int?>("--direction")
        {
            Description = "Only show this direction (1 = assemble, 2 = disassemble)."
        };

        var fromOption = new Option<DateTimeOffset?>("--from")
        {
            Description = "Only show assemblies at or after this instant (ISO 8601 UTC)."
        };

        var toOption = new Option<DateTimeOffset?>("--to")
        {
            Description = "Only show assemblies at or before this instant (ISO 8601 UTC)."
        };

        var pageOption = new Option<int?>("--page")
        {
            Description = "Page number to retrieve (starts at 1). Disables interactive paging."
        };

        var limitOption = new Option<int?>("--limit")
        {
            Description = "Maximum number of assemblies per page. Disables interactive paging."
        };

        var sortOption = new Option<string?>("--sort")
        {
            Description = "Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, articleguid, direction. Default: occurredat."
        };

        Add(articleOption);

        Add(directionOption);

        Add(fromOption);

        Add(toOption);

        Add(pageOption);

        Add(limitOption);

        Add(sortOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var article = parseResult.GetValue(articleOption);
            var direction = parseResult.GetValue(directionOption);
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
                    var result = await client.V1.Assemblies.GetAsync(request =>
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

                        if (direction.HasValue)
                        {
                            request.QueryParameters.Direction = direction.Value;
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
                        : new PageData<AssemblyDto>(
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

    private static void Render(IReadOnlyList<AssemblyDto> items)
    {
        new TableWriter<AssemblyDto>()
            .Column("GUID", a => a.Guid?.ToString())
            .Column("DIRECTION", a => EnumFormatting.Format<AssemblyDirection>(a.Direction))
            .Column("ARTICLE", a => a.ArticleGuid?.ToString())
            .Column("QUANTITY", a => a.Quantity?.Double?.ToString())
            .Column("FROM", a => a.SourceContainerGuid?.ToString())
            .Column("TO", a => a.DestinationContainerGuid?.ToString())
            .Column("OCCURRED AT", a => a.OccurredAt?.ToString("u"))
            .Column("ACTOR", a => a.ActorGuid?.ToString())
            .EmptyMessage("No assemblies found.")
            .Write(items);
    }
}
