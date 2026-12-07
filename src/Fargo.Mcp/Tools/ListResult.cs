using Fargo.Client.Models;

namespace Fargo.Mcp.Tools;

/// <summary>
/// One page of a list tool, with the paging and ordering information the model needs to ask for more.
/// </summary>
/// <param name="TotalCount">Matches across all pages.</param>
/// <param name="Sort">
/// The order of <paramref name="Items"/>, such as "occurredat descending". It is the default order when the
/// call sent no sort.
/// </param>
public sealed record ListResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int TotalPages,
    bool HasNextPage,
    string? Sort)
{
    public static ListResult<T> From(
        IReadOnlyList<T>? items,
        int? totalCount,
        int? page,
        int? totalPages,
        bool? hasNextPage,
        Sort? sort)
        => new(
            items ?? [],
            totalCount ?? 0,
            page ?? 1,
            totalPages ?? 0,
            hasNextPage ?? false,
            Describe(sort));

    private static string? Describe(Sort? sort)
        => sort?.Field is { Length: > 0 } field
            ? $"{field} {(sort.Direction == SortDirection.Descending ? "descending" : "ascending")}"
            : null;
}
