using Fargo.Core.Events;
using UnitsNet;

namespace Fargo.Application.Persistence.Repositories;

/// <summary>
/// The capacity of a container as far as capacity events are concerned.
/// </summary>
/// <param name="MaxMass"><see langword="null"/> when the container article has no maximum mass.</param>
/// <param name="ReportedBand">
/// The band of the last capacity event, or the band the container was first calculated in.
/// <see langword="null"/> for a container that has no stored figure yet.
/// </param>
public sealed record ContainerCapacityState(Guid ContainerGuid, Mass? MaxMass, CapacityBand? ReportedBand);

/// <summary>
/// Keeps the stored mass of the direct contents of each container up to date. The database marks a container when
/// something inside it changes; these methods recalculate the marked ones.
/// </summary>
public interface IContainerMetricsRepository
{
    /// <summary>
    /// Removes up to <paramref name="batchSize"/> containers from the queue of marked containers and returns them,
    /// oldest mark first. Containers locked by another process are skipped, so concurrent callers never get the same
    /// container. Must run in the same transaction as <see cref="RecalculateAsync"/>: if that fails, the marks come
    /// back.
    /// </summary>
    Task<IReadOnlyCollection<Guid>> TakeMarkedContainersAsync(int batchSize, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks containers for recalculation.
    /// </summary>
    Task MarkContainersAsync(IReadOnlyCollection<Guid> containerGuids, CancellationToken cancellationToken = default);

    /// <summary>
    /// Recalculates and stores the figure of each of the containers, and returns the ones whose figure is new or
    /// differs from the stored one. A guid that is not a container item is ignored.
    /// </summary>
    Task<IReadOnlyCollection<Guid>> RecalculateAsync(
        IReadOnlyCollection<Guid> containerGuids,
        DateTimeOffset calculatedAt,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Up to <paramref name="batchSize"/> container items with a guid greater than <paramref name="after"/>, in guid
    /// order, for walking every container.
    /// </summary>
    Task<IReadOnlyCollection<Guid>> GetContainerGuidsAfterAsync(
        Guid? after,
        int batchSize,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The containers that hold the given ones, at any depth up to <paramref name="maxDepth"/> levels, and that have a
    /// maximum mass. The given containers are not included unless another one holds them.
    /// </summary>
    Task<IReadOnlyCollection<Guid>> GetAncestorsWithMaxMassAsync(
        IReadOnlyCollection<Guid> containerGuids,
        int maxDepth,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The capacity state of each of the containers that is a container item.
    /// </summary>
    Task<IReadOnlyCollection<ContainerCapacityState>> GetCapacityStatesAsync(
        IReadOnlyCollection<Guid> containerGuids,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores the band each container was last reported in. A container without a stored figure is ignored.
    /// </summary>
    Task SetReportedBandsAsync(
        IReadOnlyDictionary<Guid, CapacityBand> bands,
        CancellationToken cancellationToken = default);
}
