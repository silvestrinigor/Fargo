using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Assemblies;
using Fargo.Core.Entities.Assemblies;

namespace Fargo.Application.Persistence.Repositories;

public interface IAssemblyQueryRepository
{
    Task<AssemblyDto?> GetInfoByGuidAsync(
        Guid assemblyGuid,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Oldest first unless <paramref name="sort"/> says otherwise (allowed fields: occurredat, articleguid, direction).
    /// An assembly is visible through the partitions of its article. Null <c>childOfAnyOfThesePartitions</c> applies no
    /// partition filter and an empty collection matches nothing; <paramref name="periodStart"/> and
    /// <paramref name="periodEnd"/> are inclusive.
    /// </summary>
    Task<PagedResult<AssemblyDto>> GetManyInfoAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Guid? articleGuid = null,
        AssemblyDirection? direction = null,
        DateTimeOffset? periodStart = null,
        DateTimeOffset? periodEnd = null,
        Sort? sort = null,
        CancellationToken cancellationToken = default);
}
