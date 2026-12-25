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
              fargo item list --status 2
              fargo item list --parent-container 00000000-0000-0000-0000-000000000001
              fargo item list --roots-only
              fargo item list --expires-before 2026-04-01T00:00:00Z --sort expiresat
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
            Description = "Sort field, optionally prefixed with '-' for descending (e.g. -name). Fields: guid, article, parentcontainer, isfixed, expiresat."
        };

        var searchOption = new Option<string?>("--search")
        {
            Description = "Case-insensitive text to match against the item name. Items without a name never match."
        };

        Add(pageOption);

        Add(limitOption);

        Add(partitionsOption);

        Add(sortOption);
        var statusOption = new Option<int?>("--status")
        {
            Description = "Only show items with this status id: 1 active, 2 lost. A lost item is in no container."
        };

        var expiresBeforeOption = new Option<DateTimeOffset?>("--expires-before")
        {
            Description = "Only show items that expire at or before this instant (ISO 8601 UTC). Use the current time for the items that already expired. An item without a production date, or whose article has no shelf life, never expires."
        };

        var parentContainerOption = new Option<Guid?>("--parent-container")
        {
            Description = "Only show items placed directly inside this container item GUID. It wins over --roots-only."
        };

        var rootsOnlyOption = new Option<bool>("--roots-only")
        {
            Description = "Only show items that are in no container."
        };

        var articleOption = new Option<Guid?>("--article")
        {
            Description = "Only show items of this article GUID."
        };

        Add(searchOption);

        Add(statusOption);

        Add(expiresBeforeOption);

        Add(parentContainerOption);

        Add(rootsOnlyOption);

        Add(articleOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var page = parseResult.GetValue(pageOption);
            var limit = parseResult.GetValue(limitOption);
            var sort = parseResult.GetValue(sortOption);
            var search = parseResult.GetValue(searchOption);
            var status = parseResult.GetValue(statusOption);
            var expiresBefore = parseResult.GetValue(expiresBeforeOption);
            var partitions = parseResult.GetValue(partitionsOption);
            var parentContainer = parseResult.GetValue(parentContainerOption);
            var rootsOnly = parseResult.GetValue(rootsOnlyOption);
            var article = parseResult.GetValue(articleOption);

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

                        if (status.HasValue)
                        {
                            request.QueryParameters.Status = status.Value;
                        }

                        if (expiresBefore.HasValue)
                        {
                            request.QueryParameters.ExpiresBefore = expiresBefore.Value;
                        }

                        if (parentContainer.HasValue)
                        {
                            request.QueryParameters.ParentContainer = parentContainer.Value;
                        }

                        if (rootsOnly)
                        {
                            request.QueryParameters.RootsOnly = true;
                        }

                        if (article.HasValue)
                        {
                            request.QueryParameters.ArticleGuid = article.Value;
                        }

                        if (partitions is { Length: > 0 })
                        {
                            request.QueryParameters.ChildOfAnyOfThesePartitions =
                                [.. partitions.Select(g => (Guid?)g)];
                        }
                    }, cancellationToken);

                    return result is null
                        ? null
                        : new PageData<ItemSummaryDto>(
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

    private static void Render(IReadOnlyList<ItemSummaryDto> items)
    {
        new TableWriter<ItemSummaryDto>()
            .Column("GUID", i => i.Guid?.ToString())
            .Column("ARTICLE", i => i.ArticleGuid?.ToString())
            .Column("CONTAINER", i => i.ParentContainerGuid?.ToString())
            .Column("FIXED", i => i.IsFixed?.ToString())
            .Column("CONTAINER ITEM", i => i.IsContainer?.ToString())
            .Column("STATUS", i => EnumFormatting.Format<ItemStatus>(i.Status))
            .Column("EXPIRES AT", i => i.ExpiresAt?.ToString("u"))
            .EmptyMessage("No items found.")
            .Write(items);
    }
}
