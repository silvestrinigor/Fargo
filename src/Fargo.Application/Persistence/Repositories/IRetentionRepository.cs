using Fargo.Core.Events;

namespace Fargo.Application.Persistence.Repositories;

/// <summary>
/// The retention jobs. Each has its own lock, so they run independently.
/// </summary>
public enum RetentionJob
{
    Events = 1,
    AuditLogs = 2,
}

/// <summary>
/// Plain deletes of expired events and audit logs. Stock events of event-tracked articles are compacted through
/// <see cref="IItemStockHistoryRepository"/> instead.
/// </summary>
public interface IRetentionRepository
{
    /// <summary>
    /// Takes the lock of <paramref name="job"/> for the lifetime of the returned handle, or returns
    /// <see langword="null"/> when another process holds it.
    /// </summary>
    Task<IAsyncDisposable?> TryAcquireJobLockAsync(RetentionJob job, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes up to <paramref name="batchSize"/> events of <paramref name="eventType"/> older than
    /// <paramref name="cutoff"/>, oldest first, and returns how many. For <see cref="EventType.Container"/> it keeps the stock events of
    /// event-tracked articles, which are compacted instead.
    /// </summary>
    Task<int> DeleteEventsBeforeAsync(
        EventType eventType,
        DateTimeOffset cutoff,
        int batchSize,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes up to <paramref name="batchSize"/> audit logs older than <paramref name="cutoff"/>, oldest first.
    /// </summary>
    Task<int> DeleteAuditLogsBeforeAsync(
        DateTimeOffset cutoff,
        int batchSize,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether any event of <paramref name="eventTypes"/> is older than <paramref name="cutoff"/>.
    /// </summary>
    Task<bool> AnyEventBeforeAsync(
        IReadOnlyCollection<EventType> eventTypes,
        DateTimeOffset cutoff,
        CancellationToken cancellationToken = default);

    Task<bool> AnyAuditLogBeforeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default);
}
