using Fargo.Application.Abstractions;
using Fargo.Application.Dtos.Retention;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Events;
using Fargo.Core.Settings;
using Microsoft.Extensions.Logging;

namespace Fargo.Application.Commands.Retention;

/// <summary>
/// Deletes the events older than their retention, in batches of <paramref name="BatchSize"/>, and lists the
/// event-tracked articles whose stock events must be compacted instead.
/// </summary>
/// <remarks>
/// Stock events of event-tracked articles are not deleted here: deleting them would change the stock. Each listed
/// article is compacted by its own <see cref="CompactArticleStockCommand"/>.
/// </remarks>
public sealed record PurgeExpiredEventsCommand(int BatchSize) : ICommand<EventRetentionRunDto>, INonAuditedCommand, ISystemOnlyCommand;

public sealed class PurgeExpiredEventsCommandHandler(
    ISettingRepository settingRepository,
    IRetentionRepository retentionRepository,
    IItemStockHistoryRepository stockHistoryRepository,
    TimeProvider timeProvider,
    ILogger<PurgeExpiredEventsCommandHandler> logger
) : ICommandHandler<PurgeExpiredEventsCommand, EventRetentionRunDto>
{
    public async Task<EventRetentionRunDto> HandleAsync(
        PurgeExpiredEventsCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(command.BatchSize);

        var settings = await settingRepository.GetAllAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();

        // Only stock events have a scheduled retention; every other kind of event is kept until its entity is deleted.
        if (Setting.EffectiveStockEventRetention(settings) is not { } retention)
        {
            return new EventRetentionRunDto(0, null, null, []);
        }

        var cutoff = now - retention;

        // Deletes the stock events that are not compacted (non-event-tracked articles); the event-tracked ones are
        // listed for compaction instead, which preserves their stock.
        var deleted = await DeleteInBatchesAsync(EventType.Stock, cutoff, command.BatchSize, cancellationToken);

        if (deleted > 0)
        {
            logger.EventsPurged(deleted, EventType.Stock, cutoff);
        }

        var articles = await stockHistoryRepository.GetArticlesToCompactAsync(cutoff, cancellationToken);

        return new EventRetentionRunDto(deleted, cutoff, retention, articles);
    }

    private async Task<long> DeleteInBatchesAsync(
        EventType eventType,
        DateTimeOffset cutoff,
        int batchSize,
        CancellationToken cancellationToken)
    {
        long total = 0;

        while (true)
        {
            var deleted = await retentionRepository.DeleteEventsBeforeAsync(eventType, cutoff, batchSize, cancellationToken);

            total += deleted;

            // A short batch means nothing older is left; the loop ends even while new events keep arriving, because
            // they are newer than the cutoff.
            if (deleted < batchSize)
            {
                return total;
            }
        }
    }
}
