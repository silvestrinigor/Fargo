using Fargo.Web.Common;

namespace Fargo.Web.Tests;

public class CreatedEntitiesTests
{
    [Fact]
    public async Task Notify_ShouldReachEverySubscriberWithTheKindAndIdentifier()
    {
        var created = new CreatedEntities();
        var seen = new List<(string, Guid)>();
        var guid = Guid.NewGuid();

        created.Created += (kind, id) => { seen.Add((kind, id)); return Task.CompletedTask; };
        created.Created += (kind, id) => { seen.Add((kind, id)); return Task.CompletedTask; };

        await created.NotifyAsync(CreatedKinds.Article, guid);

        Assert.Equal([(CreatedKinds.Article, guid), (CreatedKinds.Article, guid)], seen);
    }

    [Fact]
    public async Task Notify_WithoutSubscribers_ShouldDoNothing()
        => await new CreatedEntities().NotifyAsync(CreatedKinds.Article, Guid.NewGuid());
}
