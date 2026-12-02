using Fargo.Application.Abstractions;
using Fargo.Application.Inbox;
using Fargo.Maintenance.Options;
using Microsoft.Extensions.Options;

namespace Fargo.Maintenance.Services;

/// <summary>
/// Deletes processed and failed inbox messages received more than <see cref="InboxPurgeOptions.Retention"/>, once at startup and
/// then every <see cref="InboxPurgeOptions.PurgeInterval"/>.
/// </summary>
/// <remarks>
/// It needs only the database. A failed purge is logged and tried again at the next interval.
/// </remarks>
public sealed class InboxPurgeService(
    IServiceScopeFactory scopeFactory,
    IOptions<InboxPurgeOptions> options,
    TimeProvider timeProvider,
    ILogger<InboxPurgeService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;

        using var timer = new PeriodicTimer(settings.PurgeInterval, timeProvider);

        try
        {
            do
            {
                await PurgeOnceAsync(settings, stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
    }

    internal async Task PurgeOnceAsync(InboxPurgeOptions settings, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();

            var purge = scope.ServiceProvider
                .GetRequiredService<ICommandHandler<PurgeProcessedInboxCommand, int>>();

            await purge.HandleAsync(
                new PurgeProcessedInboxCommand(timeProvider.GetUtcNow() - settings.Retention),
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.InboxPurgeFailed(exception);
        }
    }
}
