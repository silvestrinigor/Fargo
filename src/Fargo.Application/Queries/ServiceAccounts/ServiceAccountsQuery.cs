using Fargo.Application.Abstractions;
using Fargo.Application.Common;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.ServiceAccounts;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Queries.ServiceAccounts;

public sealed record ServiceAccountsQuery(
    Pagination WithPagination,
    IReadOnlyCollection<Guid>? Guids = null
) : IQuery<PagedResult<ServiceAccountSummaryDto>>;

public sealed class ServiceAccountsQueryHandler(
    IActorRepository actorRepository,
    IServiceAccountQueryRepository serviceAccountQueryRepository,
    ICurrentActor currentActor
) : IQueryHandler<ServiceAccountsQuery, PagedResult<ServiceAccountSummaryDto>>
{
    public async Task<PagedResult<ServiceAccountSummaryDto>> HandleAsync(ServiceAccountsQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadServiceAccount);

        var partitionGuids = PartitionQueryFilter.ForPartitionedEntities(
            actor.PartitionAccessGuids,
            requestedPartitionGuids: null);

        return await serviceAccountQueryRepository.GetManyInfoAsync(
            query.WithPagination,
            partitionGuids,
            query.Guids,
            cancellationToken);
    }
}
