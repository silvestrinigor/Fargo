using Fargo.Client;
using Fargo.Client.ErrorHandling;
using Fargo.Web.Authentication;
using Fargo.Web.Common;

namespace Fargo.Web.Events;

/// <summary>
/// Lists the events of every kind as one timeline for the Events explorer, hiding the generated client types.
/// </summary>
/// <remarks>
/// The cross-kind endpoint returns a light row per event (the kind, the kind's own type, the entity it happened to,
/// the actor, the instant and an optional correlation). This service resolves the entity and actor names through the
/// shared name cache; it does not read each kind's details, which stay on the entity's own page. API errors
/// propagate as <see cref="FargoApiException"/>.
/// </remarks>
public sealed class EventService(CurrentUserApi api, NameResolver nameResolver)
{
    public async Task<EventPage> ListAsync(
        EventFilter filter, string? sort, int page, int limit, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var result = await client.V1.Events.GetAsync(request =>
        {
            request.QueryParameters.Kinds = filter.Kinds.Count > 0
                ? [.. filter.Kinds.Select(k => (int?)EventLabels.ToApiKind(k))]
                : null;
            request.QueryParameters.EventType = filter.Kinds.Count == 1 ? filter.EventType : null;
            request.QueryParameters.EntityGuid = filter.EntityGuid;
            request.QueryParameters.CorrelationGuid = filter.CorrelationGuid;
            request.QueryParameters.PeriodStart = filter.From;
            request.QueryParameters.PeriodEnd = filter.To;
            request.QueryParameters.Sort = string.IsNullOrWhiteSpace(sort) ? "-occurredat" : sort;
            request.QueryParameters.Page = page;
            request.QueryParameters.Limit = limit;
        }, cancellationToken);

        var dtos = (result?.Items ?? [])
            .Where(e => e.Guid.HasValue && e.EntityGuid.HasValue && EventLabels.FromApiKind(e.Kind) is not null)
            .ToList();

        // The subject of an item or stock event is an item, which has no name of its own, so it shows the name of
        // its article, read from the item details like the Entities list. The cross-kind entities endpoint returns
        // an item without a name, which would otherwise read as restricted even when the user can see it.
        var itemNames = await ItemNamesAsync(
            client,
            [.. dtos.Where(e => IsItemSubject(e.Kind)).Select(e => e.EntityGuid!.Value).Distinct()],
            cancellationToken);

        // Every other kind (article, partition, actor, user group) carries its own name in the shared name cache.
        var entityNames = await nameResolver.EntitiesAsync(
            dtos.Where(e => !IsItemSubject(e.Kind)).Select(e => e.EntityGuid!.Value), cancellationToken);

        var articleNames = await nameResolver.ArticlesAsync(
            dtos.Where(e => e.ArticleGuid.HasValue).Select(e => e.ArticleGuid!.Value), cancellationToken);

        var actorNames = await nameResolver.ActorsAsync(
            dtos.Select(e => e.ActorGuid).OfType<Guid>().Where(g => g != WellKnownActors.System), cancellationToken);

        var rows = dtos.Select(e =>
        {
            var kind = EventLabels.FromApiKind(e.Kind)!.Value;
            var entityGuid = e.EntityGuid!.Value;
            var entity = kind is EventKind.Item or EventKind.Stock
                ? (itemNames.TryGetValue(entityGuid, out var itemName) ? itemName : ResolvedName.Restricted)
                : (entityNames.TryGetValue(entityGuid, out var name) ? name : ResolvedName.Restricted);

            var article = e.ArticleGuid is { } articleGuid && articleNames.TryGetValue(articleGuid, out var resolved)
                ? resolved
                : (ResolvedName?)null;

            var actorGuid = e.ActorGuid ?? WellKnownActors.System;
            var actor = actorNames.TryGetValue(actorGuid, out var actorName) ? actorName : ResolvedName.Restricted;

            return new EventRow(
                e.Guid!.Value,
                kind,
                e.EventType ?? 0,
                entityGuid,
                entity,
                entity.State == ReferenceState.Available ? EventLabels.EntityHref(kind, entityGuid) : null,
                article,
                e.ArticleGuid,
                article is { State: ReferenceState.Available } && e.ArticleGuid is { } ag ? $"/articles/{ag}" : null,
                actorGuid,
                actor,
                e.OccurredAt,
                e.CorrelationGuid);
        }).ToList();

        return new EventPage(rows, result?.TotalCount ?? rows.Count, result?.HasNextPage ?? false);
    }

    private static bool IsItemSubject(int? apiKind)
        => EventLabels.FromApiKind(apiKind) is EventKind.Item or EventKind.Stock;

    /// <summary>
    /// The display name of each item by guid, which is the name of its article. Items the user cannot read are
    /// left out and shown restricted; a failed read leaves every requested item restricted until the next view.
    /// </summary>
    private async Task<IReadOnlyDictionary<Guid, ResolvedName>> ItemNamesAsync(
        FargoApiClient client, IReadOnlyCollection<Guid> itemGuids, CancellationToken cancellationToken)
    {
        if (itemGuids.Count == 0)
        {
            return new Dictionary<Guid, ResolvedName>();
        }

        try
        {
            var result = await client.V1.Items.GetAsync(request =>
            {
                request.QueryParameters.Guids = [.. itemGuids.Select(g => (Guid?)g)];
                request.QueryParameters.Limit = itemGuids.Count;
            }, cancellationToken);

            var items = (result?.Items ?? [])
                .Where(i => i.Guid.HasValue && i.ArticleGuid.HasValue)
                .ToList();

            var articleNames = await nameResolver.ArticlesAsync(
                items.Select(i => i.ArticleGuid!.Value), cancellationToken);

            return items.ToDictionary(
                i => i.Guid!.Value,
                i => articleNames.TryGetValue(i.ArticleGuid!.Value, out var name) ? name : ResolvedName.Restricted);
        }
        catch (Exception ex) when (ex is HttpRequestException or FargoApiException and not UnauthorizedApiException)
        {
            return new Dictionary<Guid, ResolvedName>();
        }
    }
}
