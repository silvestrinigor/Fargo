using Fargo.Application.Abstractions;
using Fargo.Application.Dtos.Retention;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Events;
using Microsoft.Extensions.Logging;

namespace Fargo.Application.Commands.Retention;

/// <summary>
/// Replaces the stock events of an event-tracked article older than <paramref name="Cutoff"/> with one
/// <see cref="StockEventType.StockOpeningBalance"/> per container, so the stock stays the same.
/// </summary>
/// <remarks>
/// Implements <see cref="ITransactionalCommand"/>: the exclusive stock lock of the article is held until the commit.
/// Writers that can back-date a stock event take the same lock shared and reject an instant before the horizon, so no
/// event can land behind the cutoff while, or after, the article is compacted.
/// </remarks>
public sealed record CompactArticleStockCommand(Guid ArticleGuid, DateTimeOffset Cutoff, TimeSpan Retention)
    : ICommand<ArticleStockCompactionDto>, ITransactionalCommand, INonAuditedCommand, ISystemOnlyCommand;

public sealed class CompactArticleStockCommandHandler(
    IItemStockHistoryRepository stockHistoryRepository,
    IStockEventRepository stockEventRepository,
    TimeProvider timeProvider,
    ILogger<CompactArticleStockCommandHandler> logger
) : ICommandHandler<CompactArticleStockCommand, ArticleStockCompactionDto>
{
    public async Task<ArticleStockCompactionDto> HandleAsync(
        CompactArticleStockCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        await stockHistoryRepository.AcquireArticleStockLockAsync(command.ArticleGuid, exclusive: true, cancellationToken);

        // Read after the lock, so a run that committed meanwhile is seen.
        var compaction = await stockHistoryRepository.GetCompactionAsync(command.ArticleGuid, cancellationToken);

        if (compaction is not null && command.Cutoff <= compaction.CompactedThrough)
        {
            return new ArticleStockCompactionDto(command.ArticleGuid, 0, 0, Skipped: true);
        }

        // One statement deletes the events and sums exactly the deleted rows, earlier opening balances included.
        var compacted = await stockHistoryRepository.DeleteStockEventsBeforeAsync(
            command.ArticleGuid,
            command.Cutoff,
            cancellationToken);

        foreach (var net in compacted.Nets)
        {
            stockEventRepository.Add(
                StockEvent.NewStockOpeningBalanceEvent(command.ArticleGuid, net.ContainerGuid, net.Net, command.Cutoff));
        }

        var performedAt = timeProvider.GetUtcNow();

        if (compaction is null)
        {
            stockHistoryRepository.AddCompaction(ArticleStockCompaction.New(
                command.ArticleGuid,
                command.Cutoff,
                compacted.CompactedEventCount,
                command.Retention,
                performedAt));
        }
        else
        {
            compaction.Record(command.Cutoff, compacted.CompactedEventCount, command.Retention, performedAt);
        }

        logger.StockCompacted(compacted.CompactedEventCount, command.ArticleGuid, command.Cutoff, compacted.Nets.Count);

        return new ArticleStockCompactionDto(command.ArticleGuid, compacted.CompactedEventCount, compacted.Nets.Count);
    }
}
