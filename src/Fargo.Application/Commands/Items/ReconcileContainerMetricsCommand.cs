using Fargo.Application.Abstractions;
using Fargo.Application.Persistence.Repositories;

namespace Fargo.Application.Commands.Items;

/// <summary>
/// Recalculates the stored mass of every container, in batches of <paramref name="BatchSize"/>, and returns how
/// many it did. It repairs a figure the marking missed, for example after a manual change to the data.
/// </summary>
/// <remarks>
/// A system command, exempt from audit. A change that commits while a batch is calculated marks its container again,
/// so the regular recalculation settles it.
/// </remarks>
public sealed record ReconcileContainerMetricsCommand(int BatchSize) : ICommand<int>, INonAuditedCommand, ISystemOnlyCommand;

public sealed class ReconcileContainerMetricsCommandHandler(
    IContainerMetricsRepository metricsRepository,
    TimeProvider timeProvider
) : ICommandHandler<ReconcileContainerMetricsCommand, int>
{
    public async Task<int> HandleAsync(
        ReconcileContainerMetricsCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(command.BatchSize);

        var total = 0;
        Guid? after = null;

        while (true)
        {
            var batch = await metricsRepository.GetContainerGuidsAfterAsync(after, command.BatchSize, cancellationToken);

            if (batch.Count == 0)
            {
                return total;
            }

            var changed = await metricsRepository.RecalculateAsync(batch, timeProvider.GetUtcNow(), cancellationToken);

            // A repaired figure may move a container into another capacity band, which the regular recalculation checks.
            if (changed.Count > 0)
            {
                await metricsRepository.MarkContainersAsync(changed, cancellationToken);
            }

            total += batch.Count;

            // The repository orders by the database's guid order, which is not the order of Guid.CompareTo.
            after = batch.Last();
        }
    }
}
