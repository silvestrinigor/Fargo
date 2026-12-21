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
}
