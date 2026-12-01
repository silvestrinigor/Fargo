namespace Fargo.Application.Dtos.Retention;

/// <param name="DeletedCount">Events deleted outright.</param>
/// <param name="StockCutoff">
/// The cutoff for the stock events of event-tracked articles, or <see langword="null"/> when item events have no
/// retention.
/// </param>
/// <param name="StockRetention">The retention the cutoff comes from.</param>
/// <param name="ArticlesToCompact">The event-tracked articles with stock events to compact before the cutoff.</param>
public sealed record EventRetentionRunDto(
    long DeletedCount,
    DateTimeOffset? StockCutoff,
    TimeSpan? StockRetention,
    IReadOnlyList<Guid> ArticlesToCompact
);

/// <param name="CompactedEventCount">Stock events replaced by opening balances, earlier opening balances not counted.</param>
/// <param name="OpeningBalanceCount">Opening balances written.</param>
/// <param name="Skipped">The article was already compacted up to the cutoff, so nothing changed.</param>
public sealed record ArticleStockCompactionDto(
    Guid ArticleGuid,
    long CompactedEventCount,
    int OpeningBalanceCount,
    bool Skipped = false
);

/// <param name="DeletedCount">Audit logs deleted.</param>
/// <param name="Cutoff">The cutoff used, or <see langword="null"/> when the retention is off.</param>
public sealed record RetentionResultDto(long DeletedCount, DateTimeOffset? Cutoff);
