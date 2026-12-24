using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Events;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Events;

namespace Fargo.Application.Queries.Events;

/// <summary>
/// The events of every kind in one timeline, each kind restricted to what the caller may read and access.
/// </summary>
/// <param name="Kinds">The kinds to list. Null or empty lists every kind the caller may read.</param>
/// <param name="EventType">
/// The kind's own event type number. Allowed only with exactly one requested kind, since the numbers mean
/// different things per kind.
/// </param>
/// <param name="EntityGuid">
/// Keep only the events of this entity (its subject, and the container or article for a stock event).
/// </param>
/// <param name="CorrelationGuid">Keep only the item and stock events of this operation.</param>
/// <param name="Sort"><c>occurredat</c> or <c>kind</c>, optionally with a leading <c>-</c>.</param>
public sealed record EventsQuery(
    Pagination WithPagination,
    IReadOnlyCollection<EventType>? Kinds = null,
    int? EventType = null,
    DateTimeOffset? PeriodStart = null,
    DateTimeOffset? PeriodEnd = null,
    Guid? EntityGuid = null,
    Guid? CorrelationGuid = null,
    Sort? Sort = null
) : IQuery<PagedResult<EventSummaryDto>>;

/// <remarks>
/// Each kind needs its own read-events permission; a kind the actor cannot read is left out rather than failing the
/// request, so an actor that can read none gets an empty page instead of a 403. Item and stock events share the
/// <see cref="ActionType.ReadItemEvents"/> permission.
/// </remarks>
public sealed class EventsQueryHandler(
    IActorRepository actorRepository,
    IEventQueryRepository eventQueryRepository,
    ICurrentActor currentActor
) : IQueryHandler<EventsQuery, PagedResult<EventSummaryDto>>
{
    private static readonly IReadOnlyList<(EventType Kind, ActionType Permission)> KindPermissions =
    [
        (EventType.Article, ActionType.ReadArticleEvents),
        (EventType.Container, ActionType.ReadItemEvents),
        (EventType.Stock, ActionType.ReadItemEvents),
        (EventType.Partition, ActionType.ReadPartitionEvents),
        (EventType.User, ActionType.ReadUserEvents),
        (EventType.UserGroup, ActionType.ReadUserGroupEvents),
        (EventType.ServiceAccount, ActionType.ReadServiceAccountEvents),
    ];

    public async Task<PagedResult<EventSummaryDto>> HandleAsync(
        EventsQuery query, CancellationToken cancellationToken = default)
    {
        // The event type number means a different thing per kind, so it needs exactly one requested kind.
        if (query.EventType is not null && query.Kinds is not { Count: 1 })
        {
            throw new EventTypeNeedsSingleKindFargoApplicationException();
        }

        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        var kinds = new HashSet<EventType>(
            KindPermissions.Where(kp => actor.HasPermission(kp.Permission)).Select(kp => kp.Kind));

        if (query.Kinds is { Count: > 0 })
        {
            kinds.IntersectWith(query.Kinds);
        }

        // A correlation only joins item and stock events; the other kinds never carry one.
        if (query.CorrelationGuid is not null)
        {
            kinds.IntersectWith([EventType.Container, EventType.Stock]);
        }

        if (kinds.Count == 0)
        {
            return new PagedResult<EventSummaryDto>(
                [], 0, query.WithPagination.Page.Value, query.WithPagination.Limit.Value, query.Sort);
        }

        return await eventQueryRepository.GetManyInfoAsync(
            kinds,
            [.. actor.PartitionAccessGuids],
            query.WithPagination,
            query.EventType,
            query.PeriodStart,
            query.PeriodEnd,
            query.EntityGuid,
            query.CorrelationGuid,
            query.Sort,
            cancellationToken);
    }
}
