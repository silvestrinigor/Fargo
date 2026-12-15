using Fargo.Client.ErrorHandling;
using Fargo.Web.Authentication;
using Fargo.Web.Common;

namespace Fargo.Web.Partitions;

/// <summary>
/// Lists the entities placed in a partition, one kind at a time, for the Entities topic of the Partitions page.
/// </summary>
/// <remarks>
/// The API filter keeps the entities placed directly in the partition; those in its child partitions are not
/// listed. Items have no name of their own, so they show the name of their article, read through the name cache.
/// API errors propagate as <see cref="FargoApiException"/>.
/// </remarks>
public sealed class PartitionEntitiesService(CurrentUserApi api, NameResolver nameResolver)
{
    public async Task<PartitionEntityPage> ListAsync(
        PartitionEntityKind kind,
        Guid partitionGuid,
        string? search,
        int page,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();
        Guid?[] partitions = [partitionGuid];
        var text = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        switch (kind)
        {
            case PartitionEntityKind.Article:
            {
                var result = await client.V1.Articles.GetAsync(request =>
                {
                    request.QueryParameters.ChildOfAnyOfThesePartitions = partitions;
                    request.QueryParameters.Search = text;
                    request.QueryParameters.Page = page;
                    request.QueryParameters.Limit = limit;
                }, cancellationToken);

                var rows = (result?.Items ?? [])
                    .Where(a => a.Guid.HasValue)
                    .Select(a => new PartitionEntityRow(
                        a.Guid!.Value,
                        a.Name,
                        ReferenceState.Available,
                        Blank(a.Description),
                        Inactive: a.IsActive == false,
                        Href: $"/articles/{a.Guid}"))
                    .ToList();

                return new PartitionEntityPage(rows, result?.TotalCount ?? rows.Count, result?.HasNextPage ?? false);
            }

            case PartitionEntityKind.Item:
            {
                var result = await client.V1.Items.GetAsync(request =>
                {
                    request.QueryParameters.ChildOfAnyOfThesePartitions = partitions;
                    request.QueryParameters.Search = text;
                    request.QueryParameters.Page = page;
                    request.QueryParameters.Limit = limit;
                }, cancellationToken);

                var items = (result?.Items ?? []).Where(i => i.Guid.HasValue).ToList();

                var names = await nameResolver.ArticlesAsync(
                    items.Where(i => i.ArticleGuid.HasValue).Select(i => i.ArticleGuid!.Value), cancellationToken);

                var rows = items
                    .Select(i =>
                    {
                        var name = i.ArticleGuid is { } article && names.TryGetValue(article, out var resolved)
                            ? resolved
                            : ResolvedName.Restricted;

                        return new PartitionEntityRow(
                            i.Guid!.Value, name.Name, name.State, ItemStatus: i.Status, ExpiresAt: i.ExpiresAt);
                    })
                    .ToList();

                return new PartitionEntityPage(rows, result?.TotalCount ?? rows.Count, result?.HasNextPage ?? false);
            }

            case PartitionEntityKind.User:
            {
                var result = await client.V1.Users.GetAsync(request =>
                {
                    request.QueryParameters.ChildOfAnyOfThesePartitions = partitions;
                    request.QueryParameters.Search = text;
                    request.QueryParameters.Page = page;
                    request.QueryParameters.Limit = limit;
                }, cancellationToken);

                var rows = (result?.Items ?? [])
                    .Where(u => u.Guid.HasValue)
                    .Select(u => new PartitionEntityRow(
                        u.Guid!.Value,
                        u.Nameid,
                        ReferenceState.Available,
                        Blank(string.Join(" ", new[] { u.FirstName, u.LastName }.Where(n => !string.IsNullOrWhiteSpace(n)))),
                        Inactive: u.IsActive == false,
                        Admin: u.IsAdmin == true))
                    .ToList();

                return new PartitionEntityPage(rows, result?.TotalCount ?? rows.Count, result?.HasNextPage ?? false);
            }

            default:
            {
                var result = await client.V1.UserGroups.GetAsync(request =>
                {
                    request.QueryParameters.ChildOfAnyOfThesePartitions = partitions;
                    request.QueryParameters.Search = text;
                    request.QueryParameters.Page = page;
                    request.QueryParameters.Limit = limit;
                }, cancellationToken);

                var rows = (result?.Items ?? [])
                    .Where(g => g.Guid.HasValue)
                    .Select(g => new PartitionEntityRow(
                        g.Guid!.Value,
                        g.Nameid,
                        ReferenceState.Available,
                        Blank(g.Description),
                        Inactive: g.IsActive == false,
                        Admin: g.IsAdminUserGroup == true))
                    .ToList();

                return new PartitionEntityPage(rows, result?.TotalCount ?? rows.Count, result?.HasNextPage ?? false);
            }
        }
    }

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;
}
