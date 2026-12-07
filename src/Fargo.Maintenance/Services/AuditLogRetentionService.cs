using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Retention;
using Fargo.Application.Dtos.Retention;
using Fargo.Application.Persistence.Repositories;
using Fargo.Maintenance.Options;
using Microsoft.Extensions.Options;

namespace Fargo.Maintenance.Services;

/// <summary>
/// Applies the <c>AuditLogRetention</c> setting, once at startup and then every
/// <see cref="AuditLogRetentionOptions.Interval"/>. Separate from event retention, so their intervals and failures are
/// independent.
/// </summary>
public sealed class AuditLogRetentionService(
    IServiceScopeFactory scopeFactory,
    IOptions<AuditLogRetentionOptions> options,
    TimeProvider timeProvider,
    ILogger<AuditLogRetentionService> logger) : BackgroundService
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

    internal async Task RunOnceAsync(AuditLogRetentionOptions settings, CancellationToken cancellationToken)
    {
        try
        {
            await using var lockScope = scopeFactory.CreateAsyncScope();

            var retention = lockScope.ServiceProvider.GetRequiredService<IRetentionRepository>();

            await using var jobLock = await retention.TryAcquireJobLockAsync(RetentionJob.AuditLogs, cancellationToken);

            if (jobLock is null)
            {
                logger.AuditLogRetentionSkipped();

                return;
            }

            await using var scope = scopeFactory.CreateAsyncScope();

            await scope.ServiceProvider
                .GetRequiredService<ICommandHandler<PurgeExpiredAuditLogsCommand, RetentionResultDto>>()
                .HandleAsync(new PurgeExpiredAuditLogsCommand(settings.BatchSize), cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.AuditLogRetentionFailed(exception);
        }
    }
}
