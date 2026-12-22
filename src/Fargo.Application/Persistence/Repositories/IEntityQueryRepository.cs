using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Entities;

namespace Fargo.Application.Persistence.Repositories;

public interface IEntityQueryRepository
{
    /// <summary>
    /// The kind-independent information of one entity, or <see langword="null"/> when it does not exist or none of
    /// its partitions is in <paramref name="childOfAnyOfThesePartitions"/> (when that filter is given).
    /// </summary>
    Task<EntityDto?> GetInfoByGuidAsync(
        Guid entityGuid,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The kind-independent information of the given entities, of any kind, for the ones whose partitions put them
    /// within <paramref name="childOfAnyOfThesePartitions"/> (when that filter is given). Entities the filter leaves
    /// out are simply absent from the result, so a caller tells "not accessible" from "found" by what came back.
    /// </summary>
    Task<PagedResult<EntityDto>> GetManyInfoByGuidsAsync(
        IReadOnlyCollection<Guid> guids,
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default);
}
