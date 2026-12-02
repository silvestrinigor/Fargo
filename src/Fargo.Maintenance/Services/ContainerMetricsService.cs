using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Items;
using Fargo.Maintenance.Options;
using Microsoft.Extensions.Options;

namespace Fargo.Maintenance.Services;

/// <summary>
/// Keeps the stored mass of container contents up to date, with two loops: one recalculates the containers that
/// something changed in every <see cref="ContainerMetricsOptions.Interval"/>, and one recalculates every container
/// every <see cref="ContainerMetricsOptions.ReconcileInterval"/> to repair a figure that was missed.
/// </summary>
/// <remarks>
/// Any number of instances can run it. Each takes its own batch of marked containers, and a reconciliation is a plain
/// recalculation, so two at once do the same work twice and nothing else. A failed run is logged and tried again at
/// the next interval; the containers it had taken stay marked.
/// </remarks>
public sealed class ContainerMetricsService(
    IServiceScopeFactory scopeFactory,
    IOptions<ContainerMetricsOptions> options,
    TimeProvider timeProvider,
    ILogger<ContainerMetricsService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;

        try
        {
            await Task.WhenAll(
                LoopAsync(settings.Interval, runAtStartup: true, ct => RecalculateOnceAsync(settings, ct), stoppingToken),
                LoopAsync(settings.ReconcileInterval, runAtStartup: false, ct => ReconcileOnceAsync(settings, ct), stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
    }

    private async Task LoopAsync(
        TimeSpan interval,
        bool runAtStartup,
        Func<CancellationToken, Task> run,
        CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(interval, timeProvider);

        if (runAtStartup)
        {
            await run(stoppingToken);
        }

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await run(stoppingToken);
        }
    }

    /// <summary>
    /// Recalculates the marked containers, a batch per transaction, until a batch is not full.
    /// </summary>
    internal async Task RecalculateOnceAsync(ContainerMetricsOptions settings, CancellationToken cancellationToken)
    {
        try
        {
            int count;

            do
            {
                await using var scope = scopeFactory.CreateAsyncScope();

                count = await scope.ServiceProvider
                    .GetRequiredService<ICommandHandler<RecalculateContainerMetricsCommand, int>>()
                    .HandleAsync(new RecalculateContainerMetricsCommand(settings.BatchSize), cancellationToken);
            }
            while (count >= settings.BatchSize);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.ContainerMetricsFailed(exception);
        }
    }

    internal async Task ReconcileOnceAsync(ContainerMetricsOptions settings, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();

            var count = await scope.ServiceProvider
                .GetRequiredService<ICommandHandler<ReconcileContainerMetricsCommand, int>>()
                .HandleAsync(new ReconcileContainerMetricsCommand(settings.BatchSize), cancellationToken);

            logger.ContainerMetricsReconciled(count);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.ContainerMetricsReconciliationFailed(exception);
        }
    }
}
