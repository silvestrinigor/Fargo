using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Assemblies;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Assemblies;

namespace Fargo.Application.Queries.Assemblies;

public sealed record AssembliesQuery(
    Pagination WithPagination,
    Guid? ArticleGuid = null,
    AssemblyDirection? Direction = null,
    DateTimeOffset? PeriodStart = null,
    DateTimeOffset? PeriodEnd = null,
    Sort? Sort = null
) : IQuery<PagedResult<AssemblyDto>>;

/// <remarks>
/// Requires <see cref="ActionType.ReadArticleItemEvents"/>, and only returns assemblies of articles accessible through
/// one of the actor's partitions.
/// </remarks>
public sealed class AssembliesQueryHandler(
    IActorRepository actorRepository,
    IAssemblyQueryRepository assemblyRepository,
    ICurrentActor currentActor
) : IQueryHandler<AssembliesQuery, PagedResult<AssemblyDto>>
{
    public async Task<PagedResult<AssemblyDto>> HandleAsync(AssembliesQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadArticleItemEvents);

        return await assemblyRepository.GetManyInfoAsync(
            query.WithPagination,
            actor.PartitionAccessGuids,
            query.ArticleGuid,
            query.Direction,
            query.PeriodStart,
            query.PeriodEnd,
            query.Sort,
            cancellationToken);
    }
}
