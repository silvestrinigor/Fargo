using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

public sealed class ListItemsCommand : Command
{
    public ListItemsCommand(FargoApiClient client)
        : base("list", """
            List items as a table.

            By default the list is paged interactively: a page of items is shown
            and you can press 'n' for the next page, 'p' for the previous page, or
            'q' to quit (press Enter after the key). Passing --page or --limit
            switches to a single, non-interactive fetch of exactly that page.

            Examples:
              fargo item list
              fargo item list --page 2
              fargo item list --page 1 --limit 50
              fargo item list --partitions 00000000-0000-0000-0000-000000000001
            """)
    {
        var pageOption = new Option<int?>("--page")
        {
            Description = "Page number to retrieve (starts at 1). Disables interactive paging."
        };

        var limitOption = new Option<int?>("--limit")
        {
            Description = "Maximum number of items per page. Disables interactive paging."
        };

        var partitionsOption = new Option<Guid[]?>("--partitions")
        {
            Description = "Only show items under these partition GUIDs (space-separated).",
            AllowMultipleArgumentsPerToken = true
        };

        var sortOption = new Option<string?>("--sort")
        {
            Description = "Sort field, optionally prefixed with '-' for descending (e.g. -name). Fields: guid, article, parentcontainer, isfixed."
        };

        var searchOption = new Option<string?>("--search")
        {
            Description = "Case-insensitive text to match against the article barcode of the item."
        };

        Add(pageOption);
        Add(limitOption);
        Add(partitionsOption);
        Add(sortOption);
        Add(searchOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var page = parseResult.GetValue(pageOption);
            var limit = parseResult.GetValue(limitOption);
            var sort = parseResult.GetValue(sortOption);
            var search = parseResult.GetValue(searchOption);
            var partitions = parseResult.GetValue(partitionsOption);

            await PagedListView.RunAsync(
                page,
                limit,
                fetch: async (p, l) =>
                {
                    var result = await client.V1.Items.GetAsync(request =>
                    {
                        request.QueryParameters.Page = p;
                        request.QueryParameters.Limit = l;

                        if (!string.IsNullOrWhiteSpace(sort))
                        {
                            request.QueryParameters.Sort = sort;
                        }

                        if (!string.IsNullOrWhiteSpace(search))
                        {
                            request.QueryParameters.Search = search;
                        }

                        if (partitions is { Length: > 0 })
                        {
                            request.QueryParameters.ChildOfAnyOfThesePartitions =
                                [.. partitions.Select(g => (Guid?)g)];
                        }
                    }, cancellationToken);

                    return result is null
                        ? null
                        : new PageData<ItemDto>(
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

    private static void Render(IReadOnlyList<ItemDto> items)
    {
        new TableWriter<ItemDto>()
            .Column("GUID", i => i.Guid?.ToString())
            .Column("ARTICLE", i => i.ArticleGuid?.ToString())
            .Column("CONTAINER", i => i.ParentContainerGuid?.ToString())
            .Column("FIXED", i => i.IsFixed?.ToString())
            .EmptyMessage("No items found.")
            .Write(items);
    }
}
