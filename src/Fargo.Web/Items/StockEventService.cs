using Fargo.Client.Models;
using Fargo.Web.Authentication;

namespace Fargo.Web.Items;

/// <summary>
/// Records and reads stock events of a container for the signed-in user, hiding the generated client types.
/// </summary>
/// <remarks>
/// Stock events belong to event-tracked articles: stock is a quantity in a container, not individual items. Events
/// are append-only; they are never edited or deleted. API errors propagate as
/// <see cref="Fargo.Client.ErrorHandling.FargoApiException"/>.
/// </remarks>
public sealed class StockEventService(CurrentUserApi api)
{
    /// <summary>
    /// Records the stock event described by <paramref name="model"/> against its container and returns its identifier
    /// (the correlation identifier for a move, which joins its two halves).
    /// </summary>
    public async Task<Guid> RecordAsync(StockEventRecord model, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var containerGuid = model.Container!.Guid;
        var article = model.Article!.Guid;
        var quantity = new Scalar { Double = model.Quantity!.Value };
        var occurredAt = model.OccurredAtUtc;
        var events = client.V1.StockEvents;

        var result = model.Kind switch
        {
            StockEventKind.Add => await events.Added.PostAsync(
                new StockIncreaseDto
                {
                    ArticleGuid = article,
                    ItemContainerGuid = containerGuid,
                    Quantity = quantity,
                    OccurredAt = occurredAt,
                    EnforceMaxMass = model.EnforceLimits,
                    EnforceMaxVolume = model.EnforceLimits
                },
                cancellationToken: cancellationToken),

            StockEventKind.Remove => await events.Removed.PostAsync(
                new StockDecreaseDto
                {
                    ArticleGuid = article,
                    ItemContainerGuid = containerGuid,
                    Quantity = quantity,
                    OccurredAt = occurredAt
                },
                cancellationToken: cancellationToken),

            StockEventKind.Lost => await events.Lost.PostAsync(
                new StockDecreaseDto
                {
                    ArticleGuid = article,
                    ItemContainerGuid = containerGuid,
                    Quantity = quantity,
                    OccurredAt = occurredAt
                },
                cancellationToken: cancellationToken),

            StockEventKind.Found => await events.Found.PostAsync(
                new StockIncreaseDto
                {
                    ArticleGuid = article,
                    ItemContainerGuid = containerGuid,
                    Quantity = quantity,
                    OccurredAt = occurredAt,
                    EnforceMaxMass = model.EnforceLimits,
                    EnforceMaxVolume = model.EnforceLimits
                },
                cancellationToken: cancellationToken),

            StockEventKind.Move => await events.Moved.PostAsync(
                new StockMoveDto
                {
                    ArticleGuid = article,
                    FromItemContainerGuid = containerGuid,
                    ToItemContainerGuid = model.Destination!.Guid,
                    Quantity = quantity,
                    OccurredAt = occurredAt,
                    EnforceMaxMass = model.EnforceLimits,
                    EnforceMaxVolume = model.EnforceLimits
                },
                cancellationToken: cancellationToken),

            _ => throw new InvalidOperationException($"Unknown stock event kind {model.Kind}.")
        };

        return result ?? throw new InvalidOperationException("The API recorded the stock event but returned no identifier.");
    }

    /// <summary>One page of a container's own stock events, newest first.</summary>
    public async Task<StockEventPage> ListAsync(
        Guid containerGuid, int page, int limit, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var result = await client.V1.StockEvents.GetAsync(request =>
        {
            request.QueryParameters.ContainerGuid = containerGuid;
            request.QueryParameters.Sort = "-occurredat";
            request.QueryParameters.Page = page;
            request.QueryParameters.Limit = limit;
        }, cancellationToken);

        var entries = (result?.Items ?? [])
            .Where(e => e.Guid.HasValue && e.ArticleGuid.HasValue)
            .Select(e => new StockEventEntry(
                e.Guid!.Value,
                e.ArticleGuid!.Value,
                e.EventType ?? 0,
                e.Quantity?.Double ?? 0,
                e.StockEffect ?? 0,
                e.OccurredAt,
                e.ActorGuid,
                e.CorrelationGuid))
            .ToList();

        return new StockEventPage(entries, result?.TotalCount ?? entries.Count, result?.HasNextPage ?? false);
    }
}
