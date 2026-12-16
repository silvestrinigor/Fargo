using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;

namespace Fargo.Core.Events;

/// <summary>
/// Why an article has <see cref="StockEventType.StockOpeningBalance"/> events: event retention replaced the stock events of
/// the article older than <see cref="CompactedThrough"/> with one opening balance per container.
/// </summary>
/// <remarks>
/// <para>
/// An article has at most one compaction. A later run folds the earlier balances into new ones and updates this row,
/// so <see cref="CompactedEventCount"/> counts every event replaced so far, and <see cref="CompactedThrough"/> only
/// moves forward.
/// </para>
/// <para>
/// <see cref="CompactedThrough"/> is the stock history horizon of the article: stock at an earlier instant can no
/// longer be computed, and no event may be recorded before it.
/// </para>
/// </remarks>
public sealed class ArticleStockCompaction
{
    public Guid Guid { get; private init; } = Guid.NewGuid();

    public Guid ArticleGuid { get; private init; }

    public Article Article { get; private init; } = null!;

    /// <summary>
    /// The cutoff of the latest run. Every opening balance of the article is dated at it.
    /// </summary>
    public DateTimeOffset CompactedThrough { get; private set; }

    /// <summary>
    /// How many stock events the opening balances replace, over every run. Earlier opening balances are not counted.
    /// </summary>
    public long CompactedEventCount { get; private set; }

    /// <summary>
    /// The event retention setting the latest run used.
    /// </summary>
    public TimeSpan RetentionPeriod { get; private set; }

    /// <summary>
    /// When the latest run happened.
    /// </summary>
    public DateTimeOffset PerformedAt { get; private set; }

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    // Required by EF Core.
    private ArticleStockCompaction() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

    private ArticleStockCompaction(Guid articleGuid)
    {
        ArticleGuid = articleGuid;
    }

    /// <summary>
    /// The first compaction of an article.
    /// </summary>
    /// <exception cref="FargoCoreException">See <see cref="Record"/>.</exception>
    public static ArticleStockCompaction New(
        Guid articleGuid,
        DateTimeOffset compactedThrough,
        long compactedEventCount,
        TimeSpan retentionPeriod,
        DateTimeOffset performedAt)
    {
        var compaction = new ArticleStockCompaction(articleGuid);

        compaction.Record(compactedThrough, compactedEventCount, retentionPeriod, performedAt);

        return compaction;
    }

    /// <summary>
    /// Records a run that replaced <paramref name="compactedEventCount"/> more events up to
    /// <paramref name="compactedThrough"/>.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The cutoff is earlier than the previous one, or the count is negative.
    /// </exception>
    public void Record(
        DateTimeOffset compactedThrough,
        long compactedEventCount,
        TimeSpan retentionPeriod,
        DateTimeOffset performedAt)
    {
        if (compactedThrough < CompactedThrough)
        {
            throw new FargoCoreException(
                FargoErrorCodes.StockHorizonCannotMoveBack,
                $"The stock history horizon of article '{ArticleGuid}' cannot move back from {CompactedThrough:O} to {compactedThrough:O}.",
                FargoErrorType.InvalidOperation);
        }

        if (compactedEventCount < 0)
        {
            throw new FargoCoreException(
                FargoErrorCodes.StockCompactedEventCountNegative,
                "The number of compacted events cannot be negative.",
                FargoErrorType.InvalidOperation);
        }

        CompactedThrough = compactedThrough;
        CompactedEventCount += compactedEventCount;
        RetentionPeriod = retentionPeriod;
        PerformedAt = performedAt;
    }
}
