using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Items;
using Fargo.Maintenance.Options;
using Microsoft.Extensions.Options;

namespace Fargo.Maintenance.Services;

/// <summary>
/// Records the expiry of the items whose shelf life ended, once at startup and then every
/// <see cref="ShelfLifeOptions.Interval"/>.
/// </summary>
/// <remarks>
/// Each item is reported once, whatever the number of runs or instances: the items of a batch are locked, and marked as
/// reported in the transaction that records their event. The list of expired items in the API does not depend on this
/// service, since it is computed from the items. A failed run is logged and tried again at the next interval.
/// </remarks>
public sealed class ShelfLifeService(
    IServiceScopeFactory scopeFactory,
    IOptions<ShelfLifeOptions> options,
    TimeProvider timeProvider,
    ILogger<ShelfLifeService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;

        using var timer = new PeriodicTimer(settings.Interval, timeProvider);

        try
        {
            do
            {
                await RunOnceAsync(settings, stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
    }

    /// <summary>
    /// Reports the expired items, a batch per transaction, until a batch is not full.
    /// </summary>
    internal async Task RunOnceAsync(ShelfLifeOptions settings, CancellationToken cancellationToken)
    {
        try
        {
            var total = 0;
            int count;

            do
            {
                await using var scope = scopeFactory.CreateAsyncScope();

                count = await scope.ServiceProvider
                    .GetRequiredService<ICommandHandler<ItemExpireBatchCommand, int>>()
                    .HandleAsync(new ItemExpireBatchCommand(settings.BatchSize), cancellationToken);

                total += count;
            }
            while (count >= settings.BatchSize);

            if (total > 0)
            {
                logger.ItemsExpired(total);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.ShelfLifeFailed(exception);
        }
    }
}
