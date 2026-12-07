using Fargo.Core.Common;
using Fargo.Core.Events;

namespace Fargo.Core.Tests.Items.Events;

public class ArticleItemEventCompactionTests
{
    private static readonly DateTimeOffset First = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly Guid ArticleGuid = Guid.Parse("a1000000-0000-4000-8000-000000000001");

    [Fact]
    public void New_RecordsTheRun()
    {
        var compaction = ArticleItemEventCompaction.New(ArticleGuid, First, 10, TimeSpan.FromDays(90), First.AddDays(90));

        Assert.Equal(ArticleGuid, compaction.ArticleGuid);
        Assert.Equal(First, compaction.CompactedThrough);
        Assert.Equal(10, compaction.CompactedEventCount);
        Assert.Equal(TimeSpan.FromDays(90), compaction.RetentionPeriod);
        Assert.Equal(First.AddDays(90), compaction.PerformedAt);
    }

    [Fact]
    public void Record_MovesTheHorizonForwardAndAddsTheCount()
    {
        var compaction = ArticleItemEventCompaction.New(ArticleGuid, First, 10, TimeSpan.FromDays(90), First);

        compaction.Record(First.AddHours(1), 3, TimeSpan.FromDays(30), First.AddHours(2));

        Assert.Equal(First.AddHours(1), compaction.CompactedThrough);
        Assert.Equal(13, compaction.CompactedEventCount);
        Assert.Equal(TimeSpan.FromDays(30), compaction.RetentionPeriod);
    }

    [Fact]
    public void Record_CannotMoveTheHorizonBack()
    {
        var compaction = ArticleItemEventCompaction.New(ArticleGuid, First, 10, TimeSpan.FromDays(90), First);

        Assert.Throws<FargoCoreException>(
            () => compaction.Record(First.AddSeconds(-1), 1, TimeSpan.FromDays(90), First));
    }

    [Fact]
    public void Record_RejectsANegativeCount()
    {
        var compaction = ArticleItemEventCompaction.New(ArticleGuid, First, 0, TimeSpan.FromDays(90), First);

        Assert.Throws<FargoCoreException>(
            () => compaction.Record(First, -1, TimeSpan.FromDays(90), First));
    }
}
