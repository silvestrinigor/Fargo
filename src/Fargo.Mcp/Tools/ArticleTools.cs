using Fargo.Client;
using Fargo.Client.Models;
using Fargo.Mcp.Authentication;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace Fargo.Mcp.Tools;

/// <summary>
/// Only reading supports addressing an article by external id; update, delete and inventory are addressed by
/// GUID (the server exposes no external id route for them).
/// </summary>
[McpServerToolType]
public static class ArticleTools
{

    [McpServerTool(Name = "fargo_articles_list")]
    [Description("List articles, optionally paginated, searched, sorted and filtered to those under specific partitions.")]
    public static async Task<ListResult<ArticleSummary>> ListArticlesAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("Page number to retrieve, starting at 1.")] int? page = null,
        [Description("Maximum number of articles to return per page.")] int? limit = null,
        [Description("Only return articles that belong to any of these partition GUIDs.")] Guid[]? partitions = null,
        [Description("Case-insensitive text to match against the article name or description.")] string? search = null,
        [Description("Sort field, optionally prefixed with '-' for descending (e.g. name, -name). Fields: guid, name, description, type, trackingmode.")] string? sort = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var result = await client.V1.Articles.GetAsync(request =>
        {
            if (page.HasValue)
            {
                request.QueryParameters.Page = page.Value;
            }

            if (limit.HasValue)
            {
                request.QueryParameters.Limit = limit.Value;
            }

            if (partitions is { Length: > 0 })
            {
                request.QueryParameters.ChildOfAnyOfThesePartitions =
                    [.. partitions.Select(g => (Guid?)g)];
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                request.QueryParameters.Search = search;
            }

            if (!string.IsNullOrWhiteSpace(sort))
            {
                request.QueryParameters.Sort = sort;
            }
        }, cancellationToken);

        return ListResult<ArticleSummary>.From(
            result?.Items?.Select(a => a.ToSummary()).ToArray(),
            result?.TotalCount,
            result?.Page,
            result?.TotalPages,
            result?.HasNextPage,
            result?.Sort);
    }

    [McpServerTool(Name = "fargo_article_events_list")]
    [Description("List article events: the history of what happened to articles (created, edited, activated, deactivated, partitions changed), optionally filtered by article, event type, actor, and time period. An edit lists the names of the changed fields, never their values. Each event carries the GUID of the actor that caused it (the system actor when no user or service account did). Article events belong to their article and are deleted with it, so there is no deletion event. Requires the ReadArticleEvents permission; only events of articles accessible to the caller are returned.")]
    public static async Task<ListResult<ArticleEventSummary>> ListArticleEventsAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("Only return events of this article GUID.")] Guid? articleGuid = null,
        [Description("Only return events of this type id (see fargo_metadata_get, catalog 'article-event-types').")] int? eventType = null,
        [Description("Only return events caused by this actor GUID. Events keep the actor GUID after the actor is deleted.")] Guid? actorGuid = null,
        [Description("Only return events that occurred at or after this instant (ISO 8601 UTC).")] DateTimeOffset? periodStart = null,
        [Description("Only return events that occurred at or before this instant (ISO 8601 UTC).")] DateTimeOffset? periodEnd = null,
        [Description("Page number to retrieve, starting at 1.")] int? page = null,
        [Description("Maximum number of events to return per page.")] int? limit = null,
        [Description("Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, articleeventtype, articleguid. Default: occurredat.")] string? sort = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var result = await client.V1.ArticleEvents.GetAsync(request =>
        {
            if (articleGuid.HasValue)
            {
                request.QueryParameters.ArticleGuid = articleGuid.Value;
            }

            if (eventType.HasValue)
            {
                request.QueryParameters.EventType = eventType.Value;
            }

            if (actorGuid.HasValue)
            {
                request.QueryParameters.ActorGuid = actorGuid.Value;
            }

            if (periodStart.HasValue)
            {
                request.QueryParameters.PeriodStart = periodStart.Value;
            }

            if (periodEnd.HasValue)
            {
                request.QueryParameters.PeriodEnd = periodEnd.Value;
            }

            if (page.HasValue)
            {
                request.QueryParameters.Page = page.Value;
            }

            if (limit.HasValue)
            {
                request.QueryParameters.Limit = limit.Value;
            }

            if (!string.IsNullOrWhiteSpace(sort))
            {
                request.QueryParameters.Sort = sort;
            }
        }, cancellationToken);

        return ListResult<ArticleEventSummary>.From(
            result?.Items?.Select(e => e.ToSummary()).ToArray(),
            result?.TotalCount,
            result?.Page,
            result?.TotalPages,
            result?.HasNextPage,
            result?.Sort);
    }

    [McpServerTool(Name = "fargo_articles_get")]
    [Description("Get a single article by its GUID.")]
    public static async Task<ArticleSummary?> GetArticleAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the article.")] Guid articleGuid,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var article = await client.V1.Articles[articleGuid].GetAsync(cancellationToken: cancellationToken);

        return article?.ToSummary();
    }

    [McpServerTool(Name = "fargo_articles_get_by_external_id")]
    [Description("Get a single article by its external id, the identifier another system uses for it, such as a barcode (e.g. 1234567890128). Use this to find an article's GUID, which the update, delete and inventory tools require.")]
    public static async Task<ArticleSummary?> GetArticleByExternalIdAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The external id of the article, e.g. 1234567890128.")] string externalId,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var article = await client.V1.Articles.ExternalId[externalId].GetAsync(cancellationToken: cancellationToken);

        return article?.ToSummary();
    }

    [McpServerTool(Name = "fargo_articles_create")]
    [Description("Create a plain (default) article. Variations, packs, kits and containers have their own tools (fargo_articles_create_variation, _pack, _kit, _container). Returns the GUID of the created article.")]
    public static async Task<Guid?> CreateArticleAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The name of the article.")] string name,
        [Description("An optional description of the article.")] string? description = null,
        [Description("Id of the tracking mode (see fargo_metadata_get, catalog 'article-tracking-modes'). Defaults to Entity, where each unit is an individual item; Event records aggregate quantities as movement events.")] int? trackingMode = null,
        [Description("Optional shelf life as an ISO-8601 duration, e.g. 'P30D'.")] string? shelfLife = null,
        [Description("Optional relative value of one unit, from 1 to 10. It is abstract (money or any criterion the user chooses), not a priority.")] int? unitValueScore = null,
        [Description("Optional color, e.g. a hex code like '#FF0000'.")] string? color = null,
        [Description("Optional mass as value+unit, e.g. '2.5kg'. Units: mg, g, kg, t, oz, lb (any case).")] string? mass = null,
        [Description("Optional dimension along X as value+unit, e.g. '10cm'. Units: mm, cm, m, in, ft (any case).")] string? lengthX = null,
        [Description("Optional dimension along Y as value+unit, e.g. '5cm'. Units: mm, cm, m, in, ft (any case).")] string? lengthY = null,
        [Description("Optional dimension along Z as value+unit, e.g. '2cm'. Units: mm, cm, m, in, ft (any case).")] string? lengthZ = null,
        [Description("Optional identifier of the article in another system, such as a barcode. Must be unique among articles.")] string? externalId = null,
        [Description("GUIDs of the partitions to associate the article with.")] Guid[]? partitionsToAdd = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new ArticleCreateDto
        {
            Name = name,
            Description = description,
            TrackingMode = trackingMode,
            ShelfLife = shelfLife,
            UnitValueScore = unitValueScore,
            Color = color,
            PartitionsToAdd = ToolInput.ToGuidList(partitionsToAdd)
        };

        if (!string.IsNullOrWhiteSpace(mass))
        {
            var (value, unit) = ToolInput.ParseMeasure(mass, nameof(mass));
            body.Mass = new ArticleCreateDto_mass { Value = value, Unit = unit };
        }

        var dimension = BuildDimension(lengthX, lengthY, lengthZ);
        if (dimension is not null)
        {
            body.Dimension = dimension;
        }

        if (!string.IsNullOrWhiteSpace(externalId))
        {
            body.ExternalId = externalId;
        }

        return await client.V1.Articles.PostAsync(body, cancellationToken: cancellationToken);
    }

    [McpServerTool(Name = "fargo_articles_create_variation")]
    [Description("Create a variation article: a variant of another article. The variation is tracked like its source. Returns the GUID of the created article.")]
    public static async Task<Guid?> CreateArticleVariationAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The name of the article.")] string name,
        [Description("GUID of the source article this is a variation of.")] Guid fromArticleGuid,
        [Description("An optional description of the article.")] string? description = null,
        [Description("Optional shelf life as an ISO-8601 duration, e.g. 'P30D'.")] string? shelfLife = null,
        [Description("Optional relative value of one unit, from 1 to 10. It is abstract (money or any criterion the user chooses), not a priority.")] int? unitValueScore = null,
        [Description("Optional color, e.g. a hex code like '#FF0000'.")] string? color = null,
        [Description("Optional mass as value+unit, e.g. '2.5kg'. Units: mg, g, kg, t, oz, lb (any case).")] string? mass = null,
        [Description("Optional dimension along X as value+unit, e.g. '10cm'. Units: mm, cm, m, in, ft (any case).")] string? lengthX = null,
        [Description("Optional dimension along Y as value+unit, e.g. '5cm'. Units: mm, cm, m, in, ft (any case).")] string? lengthY = null,
        [Description("Optional dimension along Z as value+unit, e.g. '2cm'. Units: mm, cm, m, in, ft (any case).")] string? lengthZ = null,
        [Description("Optional identifier of the article in another system, such as a barcode. Must be unique among articles.")] string? externalId = null,
        [Description("GUIDs of the partitions to associate the article with.")] Guid[]? partitionsToAdd = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new ArticleCreateVariationDto
        {
            Name = name,
            Description = description,
            FromArticleGuid = fromArticleGuid,
            ShelfLife = shelfLife,
            UnitValueScore = unitValueScore,
            Color = color,
            PartitionsToAdd = ToolInput.ToGuidList(partitionsToAdd)
        };

        if (!string.IsNullOrWhiteSpace(mass))
        {
            var (value, unit) = ToolInput.ParseMeasure(mass, nameof(mass));
            body.Mass = new ArticleCreateVariationDto_mass { Value = value, Unit = unit };
        }

        var dimension = BuildDimension(lengthX, lengthY, lengthZ);
        if (dimension is not null)
        {
            body.Dimension = dimension;
        }

        if (!string.IsNullOrWhiteSpace(externalId))
        {
            body.ExternalId = externalId;
        }

        return await client.V1.Articles.Variation.PostAsync(body, cancellationToken: cancellationToken);
    }

    [McpServerTool(Name = "fargo_articles_create_pack")]
    [Description("Create a pack article: a number of units of one other article. The pack is tracked like its source. Returns the GUID of the created article.")]
    public static async Task<Guid?> CreateArticlePackAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The name of the article.")] string name,
        [Description("GUID of the source article this pack is composed of.")] Guid fromArticleGuid,
        [Description("How many units of the source article one pack holds.")] double quantity,
        [Description("An optional description of the article.")] string? description = null,
        [Description("Optional shelf life as an ISO-8601 duration, e.g. 'P30D'.")] string? shelfLife = null,
        [Description("Optional relative value of one unit, from 1 to 10. It is abstract (money or any criterion the user chooses), not a priority.")] int? unitValueScore = null,
        [Description("Optional color, e.g. a hex code like '#FF0000'.")] string? color = null,
        [Description("Optional mass as value+unit, e.g. '2.5kg'. Units: mg, g, kg, t, oz, lb (any case).")] string? mass = null,
        [Description("Optional dimension along X as value+unit, e.g. '10cm'. Units: mm, cm, m, in, ft (any case).")] string? lengthX = null,
        [Description("Optional dimension along Y as value+unit, e.g. '5cm'. Units: mm, cm, m, in, ft (any case).")] string? lengthY = null,
        [Description("Optional dimension along Z as value+unit, e.g. '2cm'. Units: mm, cm, m, in, ft (any case).")] string? lengthZ = null,
        [Description("Optional identifier of the article in another system, such as a barcode. Must be unique among articles.")] string? externalId = null,
        [Description("GUIDs of the partitions to associate the article with.")] Guid[]? partitionsToAdd = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new ArticleCreatePackDto
        {
            Name = name,
            Description = description,
            FromArticleGuid = fromArticleGuid,
            Quantity = new Scalar { Double = quantity },
            ShelfLife = shelfLife,
            UnitValueScore = unitValueScore,
            Color = color,
            PartitionsToAdd = ToolInput.ToGuidList(partitionsToAdd)
        };

        if (!string.IsNullOrWhiteSpace(mass))
        {
            var (value, unit) = ToolInput.ParseMeasure(mass, nameof(mass));
            body.Mass = new ArticleCreatePackDto_mass { Value = value, Unit = unit };
        }

        var dimension = BuildDimension(lengthX, lengthY, lengthZ);
        if (dimension is not null)
        {
            body.Dimension = dimension;
        }

        if (!string.IsNullOrWhiteSpace(externalId))
        {
            body.ExternalId = externalId;
        }

        return await client.V1.Articles.Pack.PostAsync(body, cancellationToken: cancellationToken);
    }

    [McpServerTool(Name = "fargo_articles_create_kit")]
    [Description("Create a kit article: a predefined set of components, each with a quantity. The components must all share one tracking mode, which the kit is tracked by. Returns the GUID of the created article.")]
    public static async Task<Guid?> CreateArticleKitAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The name of the article.")] string name,
        [Description("Kit components, each as '<article-guid>' or '<article-guid>:<quantity>'. At least one is required.")] string[] kitComponents,
        [Description("An optional description of the article.")] string? description = null,
        [Description("Optional shelf life as an ISO-8601 duration, e.g. 'P30D'.")] string? shelfLife = null,
        [Description("Optional relative value of one unit, from 1 to 10. It is abstract (money or any criterion the user chooses), not a priority.")] int? unitValueScore = null,
        [Description("Optional color, e.g. a hex code like '#FF0000'.")] string? color = null,
        [Description("Optional mass as value+unit, e.g. '2.5kg'. Units: mg, g, kg, t, oz, lb (any case).")] string? mass = null,
        [Description("Optional dimension along X as value+unit, e.g. '10cm'. Units: mm, cm, m, in, ft (any case).")] string? lengthX = null,
        [Description("Optional dimension along Y as value+unit, e.g. '5cm'. Units: mm, cm, m, in, ft (any case).")] string? lengthY = null,
        [Description("Optional dimension along Z as value+unit, e.g. '2cm'. Units: mm, cm, m, in, ft (any case).")] string? lengthZ = null,
        [Description("Optional identifier of the article in another system, such as a barcode. Must be unique among articles.")] string? externalId = null,
        [Description("GUIDs of the partitions to associate the article with.")] Guid[]? partitionsToAdd = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new ArticleCreateKitDto
        {
            Name = name,
            Description = description,
            ShelfLife = shelfLife,
            UnitValueScore = unitValueScore,
            Color = color,
            PartitionsToAdd = ToolInput.ToGuidList(partitionsToAdd),
            KitComponents = [.. kitComponents
                .Select(token =>
                {
                    var (articleGuid, quantity) = ToolInput.ParseKitComponent(token);
                    return new ArticleKitComponentDto
                    {
                        ArticleGuid = articleGuid,
                        Quantity = quantity is { } q ? new Scalar { Double = q } : null
                    };
                })]
        };

        if (!string.IsNullOrWhiteSpace(mass))
        {
            var (value, unit) = ToolInput.ParseMeasure(mass, nameof(mass));
            body.Mass = new ArticleCreateKitDto_mass { Value = value, Unit = unit };
        }

        var dimension = BuildDimension(lengthX, lengthY, lengthZ);
        if (dimension is not null)
        {
            body.Dimension = dimension;
        }

        if (!string.IsNullOrWhiteSpace(externalId))
        {
            body.ExternalId = externalId;
        }

        return await client.V1.Articles.Kit.PostAsync(body, cancellationToken: cancellationToken);
    }

    [McpServerTool(Name = "fargo_articles_create_container")]
    [Description("Create a container article: an article that can hold items of other articles. Containers are always entity-tracked. Returns the GUID of the created article.")]
    public static async Task<Guid?> CreateArticleContainerAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The name of the article.")] string name,
        [Description("An optional description of the article.")] string? description = null,
        [Description("Optional shelf life as an ISO-8601 duration, e.g. 'P30D'.")] string? shelfLife = null,
        [Description("Optional relative value of one unit, from 1 to 10. It is abstract (money or any criterion the user chooses), not a priority.")] int? unitValueScore = null,
        [Description("Optional color, e.g. a hex code like '#FF0000'.")] string? color = null,
        [Description("Optional mass as value+unit, e.g. '2.5kg'. Units: mg, g, kg, t, oz, lb (any case).")] string? mass = null,
        [Description("Optional dimension along X as value+unit, e.g. '10cm'. Units: mm, cm, m, in, ft (any case).")] string? lengthX = null,
        [Description("Optional dimension along Y as value+unit, e.g. '5cm'. Units: mm, cm, m, in, ft (any case).")] string? lengthY = null,
        [Description("Optional dimension along Z as value+unit, e.g. '2cm'. Units: mm, cm, m, in, ft (any case).")] string? lengthZ = null,
        [Description("Optional identifier of the article in another system, such as a barcode. Must be unique among articles.")] string? externalId = null,
        [Description("The maximum mass the container can hold, as value+unit, e.g. '25kg'. Units: mg, g, kg, t, oz, lb (any case). Omit for no limit.")] string? maxMass = null,
        [Description("The maximum volume the container can use, as value+unit, e.g. '2m3'. Units: mm3, cm3, m3, in3, ft3 (any case). It is compared with the sum of the volumes (its three dimensions multiplied) of what is directly inside. Omit for no limit.")] string? maxVolume = null,
        [Description("The articles allowed inside, each as '<article-guid>' or '<article-guid>:<max-quantity>'. When any are given, only those articles may be inserted. The max quantity is optional and only valid for an entity-tracked article.")] string[]? allowedArticles = null,
        [Description("GUIDs of the partitions to associate the article with.")] Guid[]? partitionsToAdd = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new ArticleCreateContainerDto
        {
            Name = name,
            Description = description,
            ShelfLife = shelfLife,
            UnitValueScore = unitValueScore,
            Color = color,
            PartitionsToAdd = ToolInput.ToGuidList(partitionsToAdd)
        };

        if (!string.IsNullOrWhiteSpace(mass))
        {
            var (value, unit) = ToolInput.ParseMeasure(mass, nameof(mass));
            body.Mass = new ArticleCreateContainerDto_mass { Value = value, Unit = unit };
        }

        var dimension = BuildDimension(lengthX, lengthY, lengthZ);
        if (dimension is not null)
        {
            body.Dimension = dimension;
        }

        if (!string.IsNullOrWhiteSpace(externalId))
        {
            body.ExternalId = externalId;
        }

        if (!string.IsNullOrWhiteSpace(maxMass))
        {
            var (value, unit) = ToolInput.ParseMeasure(maxMass, nameof(maxMass));
            body.MaxMass = new ArticleCreateContainerDto_maxMass { Value = value, Unit = unit };
        }

        if (!string.IsNullOrWhiteSpace(maxVolume))
        {
            var (value, unit) = ToolInput.ParseMeasure(maxVolume, nameof(maxVolume));
            body.MaxVolume = new ArticleCreateContainerDto_maxVolume { Value = value, Unit = unit };
        }

        if (allowedArticles is { Length: > 0 })
        {
            body.AllowedArticles = [.. allowedArticles
                .Select(token =>
                {
                    var (articleGuid, maxQuantity) = ToolInput.ParseAllowedArticle(token);
                    return new ArticleContainerAllowedArticleDto
                    {
                        ArticleGuid = articleGuid,
                        MaxQuantity = maxQuantity is { } q
                            ? new ArticleContainerAllowedArticleDto.ArticleContainerAllowedArticleDto_maxQuantity { Double = q }
                            : null
                    };
                })];
        }

        return await client.V1.Articles.Container.PostAsync(body, cancellationToken: cancellationToken);
    }

    [McpServerTool(Name = "fargo_articles_delete")]
    [Description("Delete an article by its GUID. To delete by external id, first resolve the GUID with fargo_articles_get_by_external_id.")]
    public static async Task<string> DeleteArticleAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the article to delete.")] Guid articleGuid,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        await client.V1.Articles[articleGuid].DeleteAsync(cancellationToken: cancellationToken);

        return $"Article '{articleGuid}' deleted.";
    }

    [McpServerTool(Name = "fargo_articles_update")]
    [Description("Update an existing article by its GUID. Only the supplied fields are changed; omitted fields are left as-is. To clear a mass, shelf life, dimension or external id, use the matching remove flag. To update by external id, first resolve the GUID with fargo_articles_get_by_external_id.")]
    public static async Task<string> UpdateArticleAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the article to update.")] Guid articleGuid,
        [Description("The new name of the article. Leave null to keep the existing name.")] string? name = null,
        [Description("The new description of the article. Leave null to keep the existing description.")] string? description = null,
        [Description("The new shelf life as an ISO-8601 duration, e.g. 'P30D'.")] string? shelfLife = null,
        [Description("Set true to clear the shelf life.")] bool? removeShelfLife = null,
        [Description("The new relative value of one unit, from 1 to 10. Leave unset to keep the current value.")] int? unitValueScore = null,
        [Description("Set true to clear the unit value score.")] bool? removeUnitValueScore = null,
        [Description("The new mass as value+unit, e.g. '2.5kg'. Units: mg, g, kg, t, oz, lb (any case).")] string? mass = null,
        [Description("Set true to clear the mass.")] bool? removeMass = null,
        [Description("The new dimension along X as value+unit, e.g. '10cm'. Units: mm, cm, m, in, ft (any case).")] string? lengthX = null,
        [Description("Set true to clear the X dimension.")] bool? removeLengthX = null,
        [Description("The new dimension along Y as value+unit, e.g. '5cm'. Units: mm, cm, m, in, ft (any case).")] string? lengthY = null,
        [Description("Set true to clear the Y dimension.")] bool? removeLengthY = null,
        [Description("The new dimension along Z as value+unit, e.g. '2cm'. Units: mm, cm, m, in, ft (any case).")] string? lengthZ = null,
        [Description("Set true to clear the Z dimension.")] bool? removeLengthZ = null,
        [Description("The new external id.")] string? externalId = null,
        [Description("Set true to clear the external id.")] bool? removeExternalId = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new ArticleUpdateDto
        {
            Name = name,
            Description = description,
            ShelfLife = shelfLife,
            RemoveShelfLife = removeShelfLife,
            UnitValueScore = unitValueScore,
            RemoveUnitValueScore = removeUnitValueScore,
            RemoveMass = removeMass
        };

        if (!string.IsNullOrWhiteSpace(mass))
        {
            var (value, unit) = ToolInput.ParseMeasure(mass, nameof(mass));
            body.Mass = new ArticleUpdateDto_mass { Value = value, Unit = unit };
        }

        var dimension = BuildDimensionUpdate(lengthX, removeLengthX, lengthY, removeLengthY, lengthZ, removeLengthZ);
        if (dimension is not null)
        {
            body.Dimension = dimension;
        }

        if (!string.IsNullOrWhiteSpace(externalId))
        {
            body.ExternalId = externalId;
        }

        if (removeExternalId is not null)
        {
            body.RemoveExternalId = removeExternalId;
        }

        await client.V1.Articles[articleGuid].PatchAsync(body, cancellationToken: cancellationToken);

        return $"Article '{articleGuid}' updated.";
    }

    [McpServerTool(Name = "fargo_articles_set_active")]
    [Description("Activate or deactivate an article. An inactive article cannot get new items or stock events, cannot be the source of a variation, pack or kit, and cannot be added to a container's allowed articles or a supply order; its existing items stay. Requires the ActivateArticle permission, which is separate from the permission to update.")]
    public static async Task<string> SetArticleActiveAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the article.")] Guid articleGuid,
        [Description("true to activate, false to deactivate.")] bool isActive,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        await client.V1.Articles[articleGuid].IsActive.PutAsync(
            new ActiveStateDto { IsActive = isActive },
            cancellationToken: cancellationToken);

        return $"Article '{articleGuid}' {(isActive ? "activated" : "deactivated")}.";
    }

    [McpServerTool(Name = "fargo_articles_set_partitions")]
    [Description("Change the partitions an article belongs to in one request. At least one partition is required and none may be in both lists. The caller needs access to every partition it touches. Requires the ChangeArticlePartitions permission, which is separate from the permission to update.")]
    public static async Task<string> SetArticlePartitionsAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the article.")] Guid articleGuid,
        [Description("GUIDs of partitions to add.")] Guid[]? partitionsToAdd = null,
        [Description("GUIDs of partitions to remove.")] Guid[]? partitionsToRemove = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new PartitionMembershipsChangeDto
        {
            PartitionsToAdd = ToolInput.ToGuidList(partitionsToAdd),
            PartitionsToRemove = ToolInput.ToGuidList(partitionsToRemove)
        };

        await client.V1.Articles[articleGuid].Partitions.PutAsync(body, cancellationToken: cancellationToken);

        return $"Article '{articleGuid}' partitions updated.";
    }

    [McpServerTool(Name = "fargo_articles_get_inventory")]
    [Description("Get the inventory of an article by its GUID: the active stock, the lost stock, and the mass and volume of each. A lost item, and everything inside a lost container below the container queried, counts as lost; the container queried is never considered lost. When 'at' is supplied, the figures are reconstructed from the item containment history as it was at that instant.")]
    public static async Task<ArticleInventorySummary?> GetArticleInventoryAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The GUID of the article.")] Guid articleGuid,
        [Description("Only count items inside these container item GUIDs. When omitted, all items of the article are counted.")] Guid[]? insideItemContainerGuids = null,
        [Description("Include items in nested containers of the given containers. Defaults to true. Ignored when no containers are given.")] bool? includeDescendents = null,
        [Description("Optional instant (ISO 8601 UTC, e.g. 2026-03-01T12:00:00Z) at which to evaluate the inventory. When omitted, the current inventory is returned.")] DateTimeOffset? at = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var inventory = await client.V1.Articles[articleGuid].Inventory.GetAsync(request =>
        {
            if (insideItemContainerGuids is { Length: > 0 })
            {
                request.QueryParameters.InsideItemContainerGuids =
                    [.. insideItemContainerGuids.Select(g => (Guid?)g)];
            }

            if (includeDescendents.HasValue)
            {
                request.QueryParameters.IncludeDescendents = includeDescendents.Value;
            }

            if (at.HasValue)
            {
                request.QueryParameters.At = at.Value;
            }
        }, cancellationToken);

        return inventory?.ToSummary();
    }

    private static ArticleDimensionDto? BuildDimension(string? lengthX, string? lengthY, string? lengthZ)
    {
        var hasX = !string.IsNullOrWhiteSpace(lengthX);
        var hasY = !string.IsNullOrWhiteSpace(lengthY);
        var hasZ = !string.IsNullOrWhiteSpace(lengthZ);

        if (!hasX && !hasY && !hasZ)
        {
            return null;
        }

        var dimension = new ArticleDimensionDto();

        if (hasX)
        {
            var (value, unit) = ToolInput.ParseMeasure(lengthX!, nameof(lengthX));
            dimension.LengthX = new ArticleDimensionDto_lengthX { Value = value, Unit = unit };
        }

        if (hasY)
        {
            var (value, unit) = ToolInput.ParseMeasure(lengthY!, nameof(lengthY));
            dimension.LengthY = new ArticleDimensionDto_lengthY { Value = value, Unit = unit };
        }

        if (hasZ)
        {
            var (value, unit) = ToolInput.ParseMeasure(lengthZ!, nameof(lengthZ));
            dimension.LengthZ = new ArticleDimensionDto_lengthZ { Value = value, Unit = unit };
        }

        return dimension;
    }

    private static ArticleDimensionUpdateDto? BuildDimensionUpdate(
        string? lengthX, bool? removeLengthX,
        string? lengthY, bool? removeLengthY,
        string? lengthZ, bool? removeLengthZ)
    {
        var hasX = !string.IsNullOrWhiteSpace(lengthX);
        var hasY = !string.IsNullOrWhiteSpace(lengthY);
        var hasZ = !string.IsNullOrWhiteSpace(lengthZ);

        if (!hasX && !hasY && !hasZ && removeLengthX is null && removeLengthY is null && removeLengthZ is null)
        {
            return null;
        }

        var dimension = new ArticleDimensionUpdateDto
        {
            RemoveLengthX = removeLengthX,
            RemoveLengthY = removeLengthY,
            RemoveLengthZ = removeLengthZ
        };

        if (hasX)
        {
            var (value, unit) = ToolInput.ParseMeasure(lengthX!, nameof(lengthX));
            dimension.LengthX = new ArticleDimensionUpdateDto_lengthX { Value = value, Unit = unit };
        }

        if (hasY)
        {
            var (value, unit) = ToolInput.ParseMeasure(lengthY!, nameof(lengthY));
            dimension.LengthY = new ArticleDimensionUpdateDto_lengthY { Value = value, Unit = unit };
        }

        if (hasZ)
        {
            var (value, unit) = ToolInput.ParseMeasure(lengthZ!, nameof(lengthZ));
            dimension.LengthZ = new ArticleDimensionUpdateDto_lengthZ { Value = value, Unit = unit };
        }

        return dimension;
    }
}
