using Fargo.Core.Events;

namespace Fargo.Application.Persistence.Repositories;

/// <summary>
/// The net quantity left in a container by the stock events a compaction deleted.
/// </summary>
public sealed record ContainerNet(Guid ContainerGuid, double Net);

/// <param name="CompactedEventCount">
/// How many stock events were deleted, not counting earlier opening balances.
/// </param>
/// <param name="Nets">
/// One entry per container that still exists and whose net is not zero.
/// </param>
public sealed record CompactedStock(long CompactedEventCount, IReadOnlyList<ContainerNet> Nets);

/// <summary>
/// The stock history of event-tracked articles: the lock that orders stock writes against compaction, the stock
/// history horizon, and the compaction itself.
/// </summary>
public interface IItemStockHistoryRepository
{
    /// <summary>
    /// Takes the stock lock of the article until the current transaction ends. Writers of stock events take it
    /// shared, so they do not wait for each other; a compaction takes it exclusive. Must run inside a transaction.
    /// </summary>
    Task AcquireArticleStockLockAsync(Guid articleGuid, bool exclusive, CancellationToken cancellationToken = default);

    /// <summary>
    /// The stock history horizon of the article, or <see langword="null"/> when it was never compacted.
    /// </summary>
    Task<DateTimeOffset?> GetHorizonAsync(Guid articleGuid, CancellationToken cancellationToken = default);

    /// <summary>
    /// The latest horizon among <paramref name="articleGuids"/>, or among every article when it is
    /// <see langword="null"/> or empty. <see langword="null"/> when none was compacted.
    /// </summary>
    Task<DateTimeOffset?> GetLatestHorizonAsync(
        IReadOnlyCollection<Guid>? articleGuids,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The event-tracked articles that have stock events other than opening balances before
    /// <paramref name="cutoff"/>. An article with only an earlier opening balance is not returned, so a run does not
    /// rewrite it.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetArticlesToCompactAsync(
        DateTimeOffset cutoff,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the stock events of the article before <paramref name="cutoff"/>, earlier opening balances included,
    /// and returns the net per container computed from exactly the deleted rows, in one statement.
    /// </summary>
    Task<CompactedStock> DeleteStockEventsBeforeAsync(
        Guid articleGuid,
        DateTimeOffset cutoff,
        CancellationToken cancellationToken = default);

    Task<ArticleItemEventCompaction?> GetCompactionAsync(Guid articleGuid, CancellationToken cancellationToken = default);

    void AddCompaction(ArticleItemEventCompaction compaction);
}
