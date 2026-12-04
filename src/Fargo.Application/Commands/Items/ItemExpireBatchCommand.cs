using Fargo.Application.Abstractions;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Items;

/// <summary>
/// Records the expiry of up to <paramref name="BatchSize"/> active items whose shelf life ended, and returns how many it
/// took. A result equal to the batch size means more may be waiting.
/// </summary>
/// <remarks>
/// <para>
/// Each item gets one <see cref="ArticleItemEventType.Expired"/> event, caused by the system actor, and is marked so it is
/// reported once, whatever the number of runs or instances. The event is published as <c>item.expired</c>. An item that is
/// lost, has no production date, or whose article has no shelf life does not expire.
/// </para>
/// <para>
/// A system command, exempt from audit. Implements <see cref="ITransactionalCommand"/>: the items are locked until the
/// commit, and a failure reports none of them.
/// </para>
/// </remarks>
public sealed record ItemExpireBatchCommand(int BatchSize) : ICommand<int>, ITransactionalCommand, INonAuditedCommand;

public sealed class ItemExpireBatchCommandHandler(
    IItemRepository itemRepository,
    IArticleItemEventRepository itemEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<ItemExpireBatchCommand, int>
{
    public async Task<int> HandleAsync(ItemExpireBatchCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(command.BatchSize);

        var now = timeProvider.GetUtcNow();

        var expired = await itemRepository.TakeExpiredAsync(now, command.BatchSize, cancellationToken);

        foreach (var item in expired)
        {
            item.MarkExpiredNotified(now);

            // Dated at the instant the shelf life ended, not at the run that noticed it.
            itemEventRepository.Add(ArticleItemEvent.NewItemExpiredEvent(item, item.ExpiresAt ?? now));
        }

        return expired.Count;
    }
}