namespace Fargo.Application.Persistence.Repositories;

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
    /// Recalculates and stores the figure of each of the containers. A guid that is not a container item is ignored.
    /// </summary>
    Task RecalculateAsync(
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
}
