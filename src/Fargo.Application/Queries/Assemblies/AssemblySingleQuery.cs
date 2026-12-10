using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Dtos.Assemblies;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Queries.Assemblies;

public sealed record AssemblySingleQuery(Guid AssemblyGuid) : IQuery<AssemblyDto?>;

/// <remarks>
/// Requires <see cref="ActionType.ReadArticleItemEvents"/>: an assembly is a group of stock events. Only assemblies of
/// articles accessible through one of the actor's partitions are returned.
/// </remarks>
public sealed class AssemblySingleQueryHandler(
    IActorRepository actorRepository,
    IAssemblyQueryRepository assemblyRepository,
    ICurrentActor currentActor
) : IQueryHandler<AssemblySingleQuery, AssemblyDto?>
{
    public async Task<AssemblyDto?> HandleAsync(AssemblySingleQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadArticleItemEvents);

        return await assemblyRepository.GetInfoByGuidAsync(query.AssemblyGuid, actor.PartitionAccessGuids, cancellationToken);
    }
}
