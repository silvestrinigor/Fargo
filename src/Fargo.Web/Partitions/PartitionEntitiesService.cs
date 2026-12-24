using Fargo.Client;
using Fargo.Client.ErrorHandling;
using Fargo.Web.Authentication;
using Fargo.Web.Common;

namespace Fargo.Web.Partitions;

/// <summary>
/// Lists the entities of every kind placed in one or more partitions as one list, for the Entities topic of the
/// Partitions page and for the Entities explorer. Passing no partition lists every partition the user can access.
/// </summary>
/// <remarks>
/// The partition endpoint returns only the guid and kind of each entity, in order. This service then reads the details
/// of that page from the list endpoint of each kind, filtered by guid. The API lists the entities placed directly in
/// the partition; those in its child partitions are not listed. Items have no name of their own, so they show the
/// name of their article, read through the name cache. API errors propagate as <see cref="FargoApiException"/>.
/// </remarks>
public sealed class PartitionEntitiesService(CurrentUserApi api, NameResolver nameResolver, UserAccessService access)
{
    // The numbers of the API's EntityType, which the contract exposes as plain integers.
    private const int ArticleType = 0;
    private const int ItemType = 1;
    private const int ActorType = 2;
    private const int UserGroupType = 3;
    private const int SupplyOrderType = 5;

    public async Task<PartitionEntityPage> ListAsync(
        IReadOnlyCollection<Guid>? partitionGuids,
        IReadOnlyCollection<int>? types,
        string? search,
        int page,
        int limit,
        string? sort = null,
        CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();
        var text = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        var result = await client.V1.Entities.GetAsync(request =>
        {
            request.QueryParameters.PartitionGuids = partitionGuids is { Count: > 0 }
                ? [.. partitionGuids.Select(g => (Guid?)g)]
                : null;
            request.QueryParameters.Types = types is { Count: > 0 }
                ? [.. types.Select(t => (int?)t)]
                : null;
            request.QueryParameters.Search = text;
            request.QueryParameters.Sort = sort;
            request.QueryParameters.Page = page;
            request.QueryParameters.Limit = limit;
        }, cancellationToken);

        var entities = (result?.Items ?? [])
            .Where(e => e.Guid.HasValue && e.EntityType.HasValue)
            .Select(e => (Guid: e.Guid!.Value, Type: e.EntityType!.Value))
            .ToList();

        var details = await DetailsAsync(client, entities, cancellationToken);

        // An entity whose details are missing was removed, or became unreadable, since the list was read.
        var rows = entities
            .Select(e => details.TryGetValue(e.Guid, out var row)
                ? row
                : new PartitionEntityRow(e.Guid, KindOf(e.Type), null, ReferenceState.Restricted))
            .ToList();

        return new PartitionEntityPage(rows, result?.TotalCount ?? rows.Count, result?.HasNextPage ?? false);
    }

    // An actor stands for a user here until its details say whether it is a user or a service account.
    private static PartitionEntityKind KindOf(int type) => type switch
    {
        ArticleType => PartitionEntityKind.Article,
        ItemType => PartitionEntityKind.Item,
        UserGroupType => PartitionEntityKind.UserGroup,
        SupplyOrderType => PartitionEntityKind.SupplyOrder,
        _ => PartitionEntityKind.User
    };

    private async Task<Dictionary<Guid, PartitionEntityRow>> DetailsAsync(
        FargoApiClient client,
        IReadOnlyList<(Guid Guid, int Type)> entities,
        CancellationToken cancellationToken)
    {
        Guid?[] Of(int type) => [.. entities.Where(e => e.Type == type).Select(e => (Guid?)e.Guid)];

        var reads = new List<Task<IReadOnlyList<PartitionEntityRow>>>();

        if (Of(ArticleType) is { Length: > 0 } articles)
        {
            reads.Add(ArticlesAsync(client, articles, cancellationToken));
        }

        if (Of(ItemType) is { Length: > 0 } items)
        {
            reads.Add(ItemsAsync(client, items, cancellationToken));
        }

        // A user and a service account are both an actor, read from different lists. A list the user may not read is
        // skipped, because the API would refuse the request.
        if (Of(ActorType) is { Length: > 0 } actors)
        {
            var user = await access.GetAsync(cancellationToken);

            if (user.CanReadUsers)
            {
                reads.Add(UsersAsync(client, actors, cancellationToken));
            }

            if (user.CanReadServiceAccounts)
            {
                reads.Add(ServiceAccountsAsync(client, actors, cancellationToken));
            }
        }

        if (Of(UserGroupType) is { Length: > 0 } userGroups)
        {
            reads.Add(UserGroupsAsync(client, userGroups, cancellationToken));
        }

        if (Of(SupplyOrderType) is { Length: > 0 } supplyOrders)
        {
            reads.Add(SupplyOrdersAsync(client, supplyOrders, cancellationToken));
        }

        var rows = await Task.WhenAll(reads);

        return rows.SelectMany(r => r).ToDictionary(r => r.Guid);
    }

    private static async Task<IReadOnlyList<PartitionEntityRow>> ArticlesAsync(
        FargoApiClient client, Guid?[] guids, CancellationToken cancellationToken)
    {
        var result = await client.V1.Articles.GetAsync(request =>
        {
            request.QueryParameters.Guids = guids;
            request.QueryParameters.Limit = guids.Length;
        }, cancellationToken);

        return [.. (result?.Items ?? [])
            .Where(a => a.Guid.HasValue)
            .Select(a => new PartitionEntityRow(
                a.Guid!.Value,
                PartitionEntityKind.Article,
                a.Name,
                ReferenceState.Available,
                Blank(a.Description),
                Inactive: a.IsActive == false,
                Href: $"/articles/{a.Guid}",
                ArticleType: a.ArticleType))];
    }

    private async Task<IReadOnlyList<PartitionEntityRow>> ItemsAsync(
        FargoApiClient client, Guid?[] guids, CancellationToken cancellationToken)
    {
        var result = await client.V1.Items.GetAsync(request =>
        {
            request.QueryParameters.Guids = guids;
            request.QueryParameters.Limit = guids.Length;
        }, cancellationToken);

        var items = (result?.Items ?? []).Where(i => i.Guid.HasValue).ToList();

        var names = await nameResolver.ArticlesAsync(
            items.Where(i => i.ArticleGuid.HasValue).Select(i => i.ArticleGuid!.Value), cancellationToken);

        var types = await ArticleTypesAsync(client, items, cancellationToken);

        return [.. items.Select(i =>
        {
            var name = i.ArticleGuid is { } article && names.TryGetValue(article, out var resolved)
                ? resolved
                : ResolvedName.Restricted;

            return new PartitionEntityRow(
                i.Guid!.Value,
                PartitionEntityKind.Item,
                name.Name,
                name.State,
                ItemStatus: i.Status,
                ExpiresAt: i.ExpiresAt,
                Href: $"/items/{i.Guid}",
                ArticleType: i.ArticleGuid is { } typed && types.TryGetValue(typed, out var type) ? type : null);
        })];
    }

    // The icon of an item is the one of its article's type. A failed read only leaves the default icon.
    private static async Task<Dictionary<Guid, int?>> ArticleTypesAsync(
        FargoApiClient client, IReadOnlyList<Fargo.Client.Models.ItemSummaryDto> items, CancellationToken cancellationToken)
    {
        Guid?[] guids = [.. items.Where(i => i.ArticleGuid.HasValue).Select(i => (Guid?)i.ArticleGuid!.Value).Distinct()];

        if (guids.Length == 0)
        {
            return [];
        }

        try
        {
            var result = await client.V1.Articles.GetAsync(request =>
            {
                request.QueryParameters.Guids = guids;
                request.QueryParameters.Limit = guids.Length;
            }, cancellationToken);

            return (result?.Items ?? [])
                .Where(a => a.Guid.HasValue)
                .ToDictionary(a => a.Guid!.Value, a => a.ArticleType);
        }
        catch (Exception ex) when (ex is HttpRequestException or FargoApiException and not UnauthorizedApiException)
        {
            return [];
        }
    }
    private static async Task<IReadOnlyList<PartitionEntityRow>> UsersAsync(
        FargoApiClient client, Guid?[] guids, CancellationToken cancellationToken)
    {
        var result = await client.V1.Users.GetAsync(request =>
        {
            request.QueryParameters.Guids = guids;
            request.QueryParameters.Limit = guids.Length;
        }, cancellationToken);

        return [.. (result?.Items ?? [])
            .Where(u => u.Guid.HasValue)
            .Select(u => new PartitionEntityRow(
                u.Guid!.Value,
                PartitionEntityKind.User,
                u.Nameid,
                ReferenceState.Available,
                Blank(string.Join(" ", new[] { u.FirstName, u.LastName }.Where(n => !string.IsNullOrWhiteSpace(n)))),
                Inactive: u.IsActive == false,
                Admin: u.IsAdmin == true,
                Href: $"/users/{u.Guid}"))];
    }

    private static async Task<IReadOnlyList<PartitionEntityRow>> UserGroupsAsync(
        FargoApiClient client, Guid?[] guids, CancellationToken cancellationToken)
    {
        var result = await client.V1.UserGroups.GetAsync(request =>
        {
            request.QueryParameters.Guids = guids;
            request.QueryParameters.Limit = guids.Length;
        }, cancellationToken);

        return [.. (result?.Items ?? [])
            .Where(g => g.Guid.HasValue)
            .Select(g => new PartitionEntityRow(
                g.Guid!.Value,
                PartitionEntityKind.UserGroup,
                g.Nameid,
                ReferenceState.Available,
                Blank(g.Description),
                Inactive: g.IsActive == false,
                Admin: g.IsAdminUserGroup == true,
                Href: $"/user-groups/{g.Guid}"))];
    }

    private static async Task<IReadOnlyList<PartitionEntityRow>> ServiceAccountsAsync(
        FargoApiClient client, Guid?[] guids, CancellationToken cancellationToken)
    {
        var result = await client.V1.ServiceAccounts.GetAsync(request =>
        {
            request.QueryParameters.Guids = guids;
            request.QueryParameters.Limit = guids.Length;
        }, cancellationToken);

        return [.. (result?.Items ?? [])
            .Where(s => s.Guid.HasValue)
            .Select(s => new PartitionEntityRow(
                s.Guid!.Value,
                PartitionEntityKind.ServiceAccount,
                s.ClientId,
                ReferenceState.Available,
                Blank(s.Description),
                Inactive: s.IsActive == false,
                Href: $"/service-accounts/{s.Guid}"))];
    }

    private static async Task<IReadOnlyList<PartitionEntityRow>> SupplyOrdersAsync(
        FargoApiClient client, Guid?[] guids, CancellationToken cancellationToken)
    {
        var result = await client.V1.SupplyOrders.GetAsync(request =>
        {
            request.QueryParameters.Guids = guids;
            request.QueryParameters.Limit = guids.Length;
        }, cancellationToken);

        return [.. (result?.Items ?? [])
            .Where(o => o.Guid.HasValue)
            .Select(o => new PartitionEntityRow(
                o.Guid!.Value,
                PartitionEntityKind.SupplyOrder,
                o.Reference,
                ReferenceState.Available,
                Blank(o.Description)))];
    }

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;
}
