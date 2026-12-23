using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Partitions;
using Fargo.Core.Entities;
using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Persistence.Repositories;

public interface IPartitionEntityQueryRepository
{
    /// <summary>
    /// The entities of the given kinds placed directly in any of the partitions, not those of their child partitions.
    /// Ordered by <paramref name="sort"/> (<c>name</c> or <c>type</c>), or by name then guid when it is null.
    /// </summary>
    /// <param name="partitionGuids">The partitions to list from. Empty matches nothing.</param>
    /// <param name="types">The kinds to list. Empty matches nothing. <see cref="EntityType.Partition"/> is not listable.</param>
    /// <param name="actorTypes">Which actors an <see cref="EntityType.Actor"/> lists: users, service accounts or both.</param>
    /// <param name="search">
    /// Case-insensitive text, matched for each kind the way that kind's own list matches it. Items match the
    /// external id of their article.
    /// </param>
    /// <remarks>
    /// Items follow the rule of the item list: only active items, and none inside a lost container. The name used to
    /// order an item is the name of its article.
    /// </remarks>
    Task<PagedResult<PartitionEntityDto>> GetManyInfoAsync(
        IReadOnlyCollection<Guid> partitionGuids,
        IReadOnlySet<EntityType> types,
        IReadOnlySet<ActorType> actorTypes,
        Pagination pagination,
        Sort? sort = null,
        string? search = null,
        CancellationToken cancellationToken = default);
}
