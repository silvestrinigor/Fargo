using Fargo.Client.ErrorHandling;
using Fargo.Client.Models;
using Fargo.Web.Authentication;
using Fargo.Web.Common;
using System.Collections.Concurrent;

namespace Fargo.Web.Items;

/// <summary>
/// Reads and changes items for the signed-in user and hides the generated client types from the components.
/// </summary>
/// <remarks>
/// <para>
/// API errors propagate as <see cref="FargoApiException"/>.
/// </para>
/// <para>
/// Items are shown by their article, so the articles are read in bulk (<c>GET /v1/articles?guids=</c>) and cached for
/// the circuit, like <see cref="NameResolver"/> does for names. An article the list does not return is restricted.
/// </para>
/// </remarks>
public sealed class ItemService(CurrentUserApi api, NameResolver nameResolver, UserAccessService access)
{
    private const int ArticleBatch = 100;

    private readonly ConcurrentDictionary<Guid, ItemArticle> articles = new();

    public async Task<ItemPage> GetPageAsync(ItemQuery query, int page, int limit, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var result = await client.V1.Items.GetAsync(request =>
        {
            request.QueryParameters.Search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
            request.QueryParameters.Status = query.Status;
            request.QueryParameters.ParentContainer = query.ParentContainer;
            request.QueryParameters.RootsOnly = query.RootsOnly ? true : null;
            request.QueryParameters.ArticleGuid = query.ArticleGuid;
            request.QueryParameters.Guids = query.Guids is { Count: > 0 } ? [.. query.Guids.Select(g => (Guid?)g)] : null;
            request.QueryParameters.Page = page;
            request.QueryParameters.Limit = limit;
        }, cancellationToken);

        var items = (result?.Items ?? [])
            .Where(i => i.Guid.HasValue && i.ArticleGuid.HasValue)
            .Select(i => new ItemListItem(
                i.Guid!.Value,
                i.ArticleGuid!.Value,
                i.ParentContainerGuid,
                i.IsContainer ?? false,
                i.IsFixed ?? false,
                i.Status ?? ItemStatuses.Active,
                i.ProducedAt,
                i.ExpiresAt,
                string.IsNullOrWhiteSpace(i.Name) ? null : i.Name))
            .ToList();

        return new ItemPage(items, result?.TotalCount ?? items.Count, result?.HasNextPage ?? false);
    }

    /// <returns><see langword="null"/> when the item does not exist or the user cannot see it.</returns>
    public async Task<ItemDetails?> GetAsync(Guid itemGuid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        try
        {
            return ToDetails(await client.V1.Items[itemGuid].GetAsync(cancellationToken: cancellationToken));
        }
        catch (NotFoundApiException)
        {
            return null;
        }
    }

    /// <summary>
    /// The containers an item is in, from the outermost one down to its direct container. Empty when it is in none.
    /// </summary>
    public async Task<IReadOnlyList<ItemListItem>> GetContainerPathAsync(Guid itemGuid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        // The API lists the item first and its outermost container last.
        var chain = await client.V1.Items[itemGuid].Location.GetAsync(cancellationToken: cancellationToken) ?? [];

        return chain
            .Select(ToDetails)
            .OfType<ItemDetails>()
            .Where(i => i.Guid != itemGuid)
            .Select(i => i.AsListItem())
            .Reverse()
            .ToList();
    }

    /// <summary>One page of an item's own event history, newest first. Stock events are not included.</summary>
    public async Task<HistoryPage> GetHistoryAsync(
        Guid itemGuid, int page, int limit, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var result = await client.V1.ItemEvents.GetAsync(request =>
        {
            request.QueryParameters.ItemGuid = itemGuid;
            request.QueryParameters.Sort = "-occurredat";
            request.QueryParameters.Page = page;
            request.QueryParameters.Limit = limit;
        }, cancellationToken);

        var entries = (result?.Items ?? [])
            .Where(e => e.Guid.HasValue)
            .Select(e => new HistoryEntry(e.Guid!.Value, e.EventType ?? 0, e.OccurredAt, e.ActorGuid))
            .ToList();

        return new HistoryPage(entries, result?.TotalCount ?? entries.Count, result?.HasNextPage ?? false);
    }

    public async Task<IReadOnlyList<ContainerInventoryLine>> GetInventoryAsync(Guid containerGuid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var lines = await client.V1.Items[containerGuid].Inventory.GetAsync(cancellationToken: cancellationToken) ?? [];

        return lines.Where(l => l.ArticleGuid.HasValue)
            .Select(l => new ContainerInventoryLine(l.ArticleGuid!.Value, l.TotalCount ?? 0))
            .ToList();
    }

    public async Task<ContainerUsage?> GetUsageAsync(Guid containerGuid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var usage = await client.V1.Items[containerGuid].Usage.GetAsync(cancellationToken: cancellationToken);

        return usage is null
            ? null
            : new ContainerUsage(
                usage.Mass?.Used,
                usage.Mass?.Maximum,
                usage.Mass?.UtilizationPercentage,
                usage.Volume?.Used,
                usage.Volume?.Maximum,
                usage.Volume?.UtilizationPercentage,
                usage.ContainsItemsWithoutMass ?? false,
                usage.ContainsItemsWithoutVolume ?? false,
                usage.Mass?.Lost,
                usage.Volume?.Lost);
    }

    /// <summary>
    /// The articles of items, read once per circuit. A transient failure is not cached.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, ItemArticle>> ArticlesAsync(
        IEnumerable<Guid> articleGuids, CancellationToken cancellationToken = default)
    {
        var all = articleGuids.Distinct().ToList();
        var result = new Dictionary<Guid, ItemArticle>();

        if (!(await access.GetAsync(cancellationToken)).CanReadArticles)
        {
            return all.ToDictionary(g => g, g => new ItemArticle(g, ReferenceState.NoPermission));
        }

        var missing = new List<Guid>();

        foreach (var guid in all)
        {
            if (articles.TryGetValue(guid, out var known))
            {
                result[guid] = known;
            }
            else
            {
                missing.Add(guid);
            }
        }

        var client = await api.GetClientAsync();

        foreach (var batch in missing.Chunk(ArticleBatch))
        {
            try
            {
                var page = await client.V1.Articles.GetAsync(request =>
                {
                    request.QueryParameters.Guids = batch.Select(g => (Guid?)g).ToArray();
                    request.QueryParameters.Page = 1;
                    request.QueryParameters.Limit = batch.Length;
                }, cancellationToken);

                var found = (page?.Items ?? []).Where(a => a.Guid.HasValue).ToDictionary(a => a.Guid!.Value);

                foreach (var guid in batch)
                {
                    // Hidden or deleted: the API leaves both out of the list.
                    var article = found.TryGetValue(guid, out var a)
                        ? new ItemArticle(guid, ReferenceState.Available, a.Name ?? string.Empty, a.ArticleType, a.TrackingMode)
                        : new ItemArticle(guid, ReferenceState.Restricted);

                    articles[guid] = article;
                    result[guid] = article;
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or FargoApiException and not UnauthorizedApiException)
            {
                foreach (var guid in batch)
                {
                    result[guid] = new ItemArticle(guid, ReferenceState.Unavailable);
                }
            }
        }

        return result;
    }

    /// <summary>
    /// A copy of <paramref name="item"/> with the names of its partitions.
    /// </summary>
    public async Task<ItemDetails> ResolvePartitionNamesAsync(ItemDetails item, CancellationToken cancellationToken = default)
    {
        var names = await nameResolver.PartitionsAsync(item.Partitions.Select(p => p.Guid), cancellationToken);

        return item with
        {
            Partitions = item.Partitions
                .Select(p => names.GetValueOrDefault(p.Guid) is { } name ? p with { Name = name.Name, State = name.State } : p with { State = ReferenceState.Unavailable })
                .ToList()
        };
    }

    /// <summary>
    /// Creates one item of an article. One request.
    /// </summary>
    public async Task<Guid> CreateAsync(ItemCreateModel model, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var guid = await client.V1.Items.PostAsync(
            new ItemCreateDto
            {
                ArticleGuid = model.Article!.Guid,
                ParentItemContainerGuid = model.Container?.Guid,
                Name = string.IsNullOrWhiteSpace(model.Name) ? null : model.Name.Trim(),
                Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description,
                PartitionsToAdd = model.Partitions.Select(p => (Guid?)p.Guid).ToList(),
                ProducedAt = model.ProducedNow ? null : model.ProducedOn is { } day ? new DateTimeOffset(day.Date, TimeSpan.Zero) : null,
                ProducedNow = model.ProducedNow
            },
            cancellationToken: cancellationToken);

        return guid ?? throw new InvalidOperationException("The API created the item without returning its identifier.");
    }

    /// <summary>
    /// Changes the name and note of an item. A <see langword="null"/> field is left unchanged; an empty string clears it.
    /// </summary>
    public async Task UpdateAsync(Guid itemGuid, string? name, string? description, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.Items[itemGuid].PatchAsync(
            new ItemUpdateDto { Name = name, Description = description },
            cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Assembles a kit or pack item. One request.
    /// </summary>
    /// <remarks>
    /// A normal kit or pack takes component items, which go inside the new item. A cross-mode pack (an entity-tracked
    /// pack of an event-tracked source) instead consumes event stock from <see cref="KitAssembleModel.Container"/> and
    /// sends no component items.
    /// </remarks>
    public async Task<Guid> AssembleAsync(KitAssembleModel model, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var dto = model.CrossMode
            ? new ItemAssembleDto
            {
                KitArticleGuid = model.Kit!.Guid,
                ComponentItemGuids = null,
                ContainerGuid = model.Container?.Guid,
                RestoreItemGuid = model.RestoreItemGuid,
                PartitionsToAdd = model.Partitions.Select(p => (Guid?)p.Guid).ToList()
            }
            : new ItemAssembleDto
            {
                KitArticleGuid = model.Kit!.Guid,
                ComponentItemGuids = model.Components.Select(c => (Guid?)c.Guid).ToList(),
                PartitionsToAdd = model.Partitions.Select(p => (Guid?)p.Guid).ToList()
            };

        var guid = await client.V1.Items.Assemble.PostAsync(dto, cancellationToken: cancellationToken);

        return guid ?? throw new InvalidOperationException("The API assembled the kit without returning its identifier.");
    }

    /// <summary>
    /// Takes a kit item apart. The kit item is consumed and its components are freed.
    /// </summary>
    public async Task DisassembleAsync(Guid kitItemGuid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.Items.Disassemble.PostAsync(new ItemDisassembleDto { KitItemGuid = kitItemGuid }, cancellationToken: cancellationToken);
    }

    /// <param name="enforceLimits">Refuse the move when it would exceed the maximum mass or volume of the container.</param>
    public async Task MoveAsync(Guid itemGuid, Guid containerGuid, bool enforceLimits, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.Items[itemGuid].Location.PutAsync(
            new ItemSetLocationDto { ParentItemContainerGuid = containerGuid, EnforceMaxMass = enforceLimits, EnforceMaxVolume = enforceLimits },
            cancellationToken: cancellationToken);
    }

    public async Task RemoveFromContainerAsync(Guid itemGuid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.Items[itemGuid].Location.DeleteAsync(cancellationToken: cancellationToken);
    }

    public async Task SetLostAsync(Guid itemGuid, bool isLost, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.Items[itemGuid].Lost.PutAsync(new ItemSetLostDto { IsLost = isLost }, cancellationToken: cancellationToken);
    }

    public async Task SetFixedAsync(Guid itemGuid, bool isFixed, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.Items[itemGuid].Fixed.PutAsync(new ItemSetFixedDto { IsFixed = isFixed }, cancellationToken: cancellationToken);
    }

    public async Task DeleteAsync(Guid itemGuid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.Items[itemGuid].DeleteAsync(cancellationToken: cancellationToken);
    }

    public async Task SetPartitionsAsync(
        Guid itemGuid, IReadOnlyCollection<Guid> add, IReadOnlyCollection<Guid> remove, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.Items[itemGuid].Partitions.PutAsync(
            new PartitionMembershipsChangeDto
            {
                PartitionsToAdd = add.Select(g => (Guid?)g).ToList(),
                PartitionsToRemove = remove.Select(g => (Guid?)g).ToList()
            },
            cancellationToken: cancellationToken);
    }

    private static ItemDetails? ToDetails(ItemDto? dto)
        => dto is { Guid: { } guid, ArticleGuid: { } article }
            ? new ItemDetails(
                guid,
                article,
                dto.ParentContainerGuid,
                dto.IsContainer ?? false,
                dto.IsFixed ?? false,
                dto.Status ?? ItemStatuses.Active,
                dto.ProducedAt,
                dto.ExpiresAt,
                dto.InsideLostContainer ?? false,
                string.IsNullOrWhiteSpace(dto.Name) ? null : dto.Name,
                string.IsNullOrEmpty(dto.Description) ? null : dto.Description,
                (dto.Partitions ?? []).Where(p => p.HasValue).Select(p => new NamedReference(p!.Value, null)).ToList())
            : null;
}
