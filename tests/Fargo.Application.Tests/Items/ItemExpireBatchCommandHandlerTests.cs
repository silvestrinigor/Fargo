using Fargo.Application.Commands.Items;
using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Fargo.Application.Tests.Items;

public class ItemExpireBatchCommandHandlerTests
{
    private readonly IItemRepository itemRepository = Substitute.For<IItemRepository>();
    private readonly IItemEventRepository itemEventRepository = Substitute.For<IItemEventRepository>();
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero));

    private ItemExpireBatchCommandHandler CreateHandler() => new(itemRepository, itemEventRepository, clock);

    private static Item Expiring(DateTimeOffset producedAt, TimeSpan shelfLife)
    {
        var article = Article.NewArticle(new Name("Milk"));
        article.ShelfLife = shelfLife;

        return Item.CreateItem(article, producedAt);
    }

    [Fact]
    public async Task ShouldReportEachTakenItemOnce_WithAnEventDatedAtItsExpiry()
    {
        var first = Expiring(new DateTimeOffset(2026, 4, 1, 0, 0, 0, TimeSpan.Zero), TimeSpan.FromDays(10));
        var second = Expiring(new DateTimeOffset(2026, 4, 10, 0, 0, 0, TimeSpan.Zero), TimeSpan.FromDays(5));
        itemRepository.TakeExpiredAsync(clock.GetUtcNow(), 100, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Item>>([first, second]));
        itemRepository.GetGuidsInsideLostContainerAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>()));

        var count = await CreateHandler().HandleAsync(new ItemExpireBatchCommand(100));

        Assert.Equal(2, count);
        Assert.Equal(clock.GetUtcNow(), first.ExpiredNotifiedAt);
        Assert.Equal(clock.GetUtcNow(), second.ExpiredNotifiedAt);
        itemEventRepository.Received(1).Add(Arg.Is<ItemEvent>(e => e != null &&
            e.ItemGuid == first.Guid
            && e.ItemEventType == ItemEventType.Expired
            && e.OccurredAt == first.ExpiresAt
            && e.ActorGuid == FargoCoreWellKnowGuids.SystemActorGuid
            && e.ExpiredWhileLost == false
            && e.ExpiredInsideLostContainer == false));
        itemEventRepository.Received(1).Add(Arg.Is<ItemEvent>(e => e != null && e.ItemGuid == second.Guid && e.OccurredAt == second.ExpiresAt));
    }

    [Fact]
    public async Task WithNothingExpired_ShouldDoNothing()
    {
        itemRepository.TakeExpiredAsync(Arg.Any<DateTimeOffset>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Item>>([]));

        Assert.Equal(0, await CreateHandler().HandleAsync(new ItemExpireBatchCommand(100)));

        itemEventRepository.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task ShouldRejectABatchSizeThatIsNotPositive()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => CreateHandler().HandleAsync(new ItemExpireBatchCommand(0)));
    }
}
