using Fargo.Core.Entities.Articles;
using Fargo.Core.Events;
using Fargo.Core.Informations;

namespace Fargo.Core.Tests.Items.Events;

public class ArticleEventTests
{
    private static readonly DateTimeOffset Instant = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid Actor = Guid.Parse("7a1c0000-0000-4000-8000-0000000000ac");

    private static Article Widget() => Article.NewArticle(new Name("Widget"));

    [Fact]
    public void EveryFactory_ShouldRecordTheArticleTheTypeAndTheActor()
    {
        var article = Widget();

        var events = new[]
        {
            (ArticleEvent.NewCreatedEvent(article, Instant, Actor), ArticleEventType.Created),
            (ArticleEvent.NewEditedEvent(article, ["name"], Instant, Actor), ArticleEventType.Edited),
            (ArticleEvent.NewActivatedEvent(article, Instant, Actor), ArticleEventType.Activated),
            (ArticleEvent.NewDeactivatedEvent(article, Instant, Actor), ArticleEventType.Deactivated),
            (ArticleEvent.NewPartitionsChangedEvent(article, Instant, Actor), ArticleEventType.PartitionsChanged),
        };

        foreach (var (articleEvent, type) in events)
        {
            Assert.Equal(article.Guid, articleEvent.ArticleGuid);
            Assert.Equal(type, articleEvent.ArticleEventType);
            Assert.Equal(EventType.Article, articleEvent.EventType);
            Assert.Equal(Actor, articleEvent.ActorGuid);
            Assert.Equal(Instant, articleEvent.OccurredAt);
        }
    }

    [Fact]
    public void NewEditedEvent_ShouldKeepTheChangedFields()
        => Assert.Equal(
            ["name", "mass"],
            ArticleEvent.NewEditedEvent(Widget(), ["name", "mass"], Instant, Actor).ChangedFields);

    [Fact]
    public void NewEditedEvent_WithoutFields_ShouldThrow()
        => Assert.Throws<ArgumentException>(() => ArticleEvent.NewEditedEvent(Widget(), [], Instant, Actor));

    [Fact]
    public void EventsOtherThanEdited_ShouldHaveNoChangedFields()
        => Assert.Empty(ArticleEvent.NewCreatedEvent(Widget(), Instant, Actor).ChangedFields);

    [Fact]
    public void ThereIsNoDeletionEvent()
        => Assert.DoesNotContain(Enum.GetNames<ArticleEventType>(), name => name.Contains("Delet"));
}
