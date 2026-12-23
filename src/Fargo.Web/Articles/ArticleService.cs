using Fargo.Client.ErrorHandling;
using Fargo.Client.Models;
using Fargo.Web.Authentication;
using Fargo.Web.Common;

namespace Fargo.Web.Articles;

/// <summary>
/// Reads articles for the signed-in user and hides the generated client types from the components.
/// </summary>
/// <remarks>
/// The list keeps the order the API returns. API errors propagate as <see cref="FargoApiException"/>.
/// </remarks>
public sealed class ArticleService(CurrentUserApi api, NameResolver nameResolver)
{
    /// <summary>One page of an article's history, newest first.</summary>
    public async Task<HistoryPage> GetHistoryAsync(
        Guid articleGuid, int page, int limit, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var result = await client.V1.ArticleEvents.GetAsync(request =>
        {
            request.QueryParameters.ArticleGuid = articleGuid;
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

    public async Task<ArticleListPage> SearchAsync(
        string? search, int page, int limit, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var result = await client.V1.Articles.GetAsync(request =>
        {
            request.QueryParameters.Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
            request.QueryParameters.Page = page;
            request.QueryParameters.Limit = limit;
        }, cancellationToken);

        var items = (result?.Items ?? [])
            .Where(a => a.Guid.HasValue)
            .Select(a => new ArticleListItem(
                a.Guid!.Value,
                a.Name ?? string.Empty,
                a.Description,
                a.IsActive ?? true,
                a.ArticleType,
                a.TrackingMode))
            .ToList();

        return new ArticleListPage(items, result?.TotalCount ?? items.Count, result?.HasNextPage ?? false);
    }

    /// <returns><see langword="null"/> when the article does not exist or the user cannot see it.</returns>
    /// <remarks>
    /// Referenced articles carry no name yet, so the article shows without waiting for them; fill them in with
    /// <see cref="ResolveReferenceNamesAsync"/>.
    /// </remarks>
    public async Task<ArticleDetails?> GetAsync(Guid articleGuid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        ArticleDto? dto;

        try
        {
            dto = await client.V1.Articles[articleGuid].GetAsync(cancellationToken: cancellationToken);
        }
        catch (NotFoundApiException)
        {
            return null;
        }

        if (dto is null)
        {
            return null;
        }

        ArticleReference? Reference(Guid? guid, Scalar? quantity = null)
            => guid is { } g ? new ArticleReference(g, null, Format(quantity)) : null;

        var container = dto.Container is null
            ? null
            : new ArticleContainerInfo(
                dto.Container.MaxMass,
                dto.Container.MaxVolume,
                (dto.Container.AllowedArticles ?? [])
                    .Select(a => Reference(a.ArticleGuid, null) is { } r
                        ? r with { Quantity = a.MaxQuantity?.Double?.ToString() ?? a.MaxQuantity?.String }
                        : null)
                    .OfType<ArticleReference>()
                    .ToList());

        return new ArticleDetails(
            articleGuid,
            dto.Name ?? string.Empty,
            dto.Description,
            dto.ExternalId,
            dto.IsActive ?? true,
            dto.Color,
            dto.ArticleType,
            dto.TrackingMode,
            dto.Mass,
            dto.ShelfLife,
            FormatDimension(dto.Dimension),
            new ArticleLengths(dto.Dimension?.LengthX, dto.Dimension?.LengthY, dto.Dimension?.LengthZ),
            dto.UnitValueScore,
            (dto.Partitions ?? []).Where(p => p.HasValue).Select(p => new NamedReference(p!.Value, null)).ToList(),
            Reference(dto.Pack?.FromArticleGuid, dto.Pack?.Quantity),
            Reference(dto.Variation?.FromArticleGuid),
            (dto.KitComponents ?? [])
                .Select(k => Reference(k.ArticleGuid, k.Quantity))
                .OfType<ArticleReference>()
                .ToList(),
            container);
    }

    /// <summary>
    /// Returns a copy of <paramref name="details"/> with the names of the articles and partitions it refers to. A
    /// name that cannot be read is replaced by the identifier.
    /// </summary>
    public async Task<ArticleDetails> ResolveReferenceNamesAsync(
        ArticleDetails details, CancellationToken cancellationToken = default)
    {
        var references = new[] { details.PackOf, details.VariationOf }
            .Concat(details.KitComponents)
            .Concat(details.Container?.AllowedArticles ?? [])
            .OfType<ArticleReference>()
            .Select(r => r.Guid);

        var articleNamesTask = nameResolver.ArticlesAsync(references, cancellationToken);
        var partitionNamesTask = nameResolver.PartitionsAsync(details.Partitions.Select(p => p.Guid), cancellationToken);

        var names = await articleNamesTask;
        var partitionNames = await partitionNamesTask;

        ArticleReference Named(ArticleReference reference)
            => names.GetValueOrDefault(reference.Guid) is { } name
                ? reference with { Name = name.Name, State = name.State }
                : reference with { State = ReferenceState.Unavailable };

        return details with
        {
            PackOf = details.PackOf is null ? null : Named(details.PackOf),
            VariationOf = details.VariationOf is null ? null : Named(details.VariationOf),
            KitComponents = details.KitComponents.Select(Named).ToList(),
            Partitions = details.Partitions
                .Select(p => partitionNames.GetValueOrDefault(p.Guid) is { } name
                    ? p with { Name = name.Name, State = name.State }
                    : p with { State = ReferenceState.Unavailable })
                .ToList(),
            Container = details.Container is null
                ? null
                : details.Container with { AllowedArticles = details.Container.AllowedArticles.Select(Named).ToList() }
        };
    }

    /// <summary>
    /// Sends the changed parts of an article, one endpoint each: fields, then partitions. Changes built for one topic
    /// hold one part, so the save is one request. When there are more, a failure stops the save and the result says
    /// which parts were saved.
    /// </summary>
    /// <remarks>
    /// An expired session is not caught: the caller sends the user to sign in.
    /// </remarks>
    public async Task<ArticleSaveResult> SaveAsync(
        Guid articleGuid, ArticleChanges changes, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();
        var article = client.V1.Articles[articleGuid];

        var steps = new List<(ArticleSavePart Part, Func<Task> Send)>();

        if (changes.Fields is { } fields)
        {
            steps.Add((ArticleSavePart.Fields, () => article.PatchAsync(fields, cancellationToken: cancellationToken)));
        }

        if (changes.HasPartitionChanges)
        {
            steps.Add((ArticleSavePart.Partitions, () => article.Partitions.PutAsync(
                new PartitionMembershipsChangeDto
                {
                    PartitionsToAdd = changes.PartitionsToAdd.Select(g => (Guid?)g).ToList(),
                    PartitionsToRemove = changes.PartitionsToRemove.Select(g => (Guid?)g).ToList()
                },
                cancellationToken: cancellationToken)));
        }

        var saved = new List<ArticleSavePart>();

        foreach (var (part, send) in steps)
        {
            try
            {
                await send();
            }
            catch (Exception ex) when (ex is HttpRequestException or FargoApiException and not UnauthorizedApiException)
            {
                return new ArticleSaveResult(saved, part, ex);
            }

            saved.Add(part);
        }

        nameResolver.ForgetArticle(articleGuid);

        return new ArticleSaveResult(saved, null, null);
    }

    /// <summary>
    /// Creates an article of the type chosen in <paramref name="model"/>. One request.
    /// </summary>
    /// <returns>The identifier of the new article.</returns>
    /// <exception cref="FargoApiException">The API refused the article.</exception>
    public async Task<Guid> CreateAsync(ArticleCreateModel model, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var request = ArticleCreateRequestBuilder.Build(model);
        var articles = client.V1.Articles;

        // Each type has its own endpoint, which takes only the fields that apply to it.
        var guid = request.Body switch
        {
            ArticleCreateVariationDto variation => await articles.Variation.PostAsync(variation, cancellationToken: cancellationToken),
            ArticleCreatePackDto pack => await articles.Pack.PostAsync(pack, cancellationToken: cancellationToken),
            ArticleCreateKitDto kit => await articles.Kit.PostAsync(kit, cancellationToken: cancellationToken),
            ArticleCreateContainerDto container => await articles.Container.PostAsync(container, cancellationToken: cancellationToken),
            ArticleCreateDto article => await articles.PostAsync(article, cancellationToken: cancellationToken),
            _ => throw new InvalidOperationException($"Unknown article type {request.Type}.")
        };

        return guid ?? throw new InvalidOperationException("The API created the article but returned no identifier.");
    }

    /// <summary>
    /// Deletes an article. One request, separate from deactivating it.
    /// </summary>
    /// <exception cref="FargoApiException">The API refused the change.</exception>
    /// <remarks>
    /// The API refuses an article that has items or that another article is built from.
    /// </remarks>
    public async Task DeleteAsync(Guid articleGuid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.Articles[articleGuid].DeleteAsync(cancellationToken: cancellationToken);

        nameResolver.ForgetArticle(articleGuid);
    }

    /// <summary>
    /// Activates or deactivates an article. One request, separate from editing its fields.
    /// </summary>
    public async Task SetActiveAsync(Guid articleGuid, bool isActive, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.Articles[articleGuid].IsActive.PutAsync(
            new ActiveStateDto { IsActive = isActive },
            cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Partitions whose name or description matches <paramref name="search"/>, first page only.
    /// </summary>
    public async Task<IReadOnlyList<NamedReference>> SearchPartitionsAsync(
        string? search, int limit, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var result = await client.V1.Partitions.GetAsync(request =>
        {
            request.QueryParameters.Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
            request.QueryParameters.Page = 1;
            request.QueryParameters.Limit = limit;
        }, cancellationToken);

        return (result?.Items ?? [])
            .Where(p => p.Guid.HasValue)
            .Select(p => p.Name is { } name
                ? new NamedReference(p.Guid!.Value, name)
                : new NamedReference(p.Guid!.Value, null, ReferenceState.Unavailable))
            .ToList();
    }

    public async Task<ArticleStock?> GetStockAsync(Guid articleGuid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var dto = await client.V1.Articles[articleGuid].Inventory.GetAsync(cancellationToken: cancellationToken);

        return dto is null
            ? null
            : new ArticleStock(dto.Active, dto.Lost, dto.ActiveMass, dto.ActiveVolume, dto.LostMass, dto.LostVolume);
    }

    private static string? Format(Scalar? scalar)
        => scalar?.Double?.ToString() ?? scalar?.String;

    private static string? FormatDimension(ArticleDimensionDto? dimension)
        => dimension is { LengthX: not null, LengthY: not null, LengthZ: not null }
            ? $"{dimension.LengthX} × {dimension.LengthY} × {dimension.LengthZ}"
            : null;
}
