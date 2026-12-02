using Fargo.Application.Abstractions;
using Fargo.Application.Persistence.Repositories;

namespace Fargo.Application.Commands.Items;

/// <summary>
/// Recalculates the stored mass of up to <paramref name="BatchSize"/> containers that something changed in, and
/// returns how many it did. A result equal to the batch size means more may be waiting.
/// </summary>
/// <remarks>
/// A system command, exempt from audit. Implements <see cref="ITransactionalCommand"/>: a failure puts the taken
/// containers back in the queue.
/// </remarks>
public sealed record RecalculateContainerMetricsCommand(int BatchSize)
    : ICommand<int>, ITransactionalCommand, INonAuditedCommand;

public sealed class RecalculateContainerMetricsCommandHandler(
    IContainerMetricsRepository metricsRepository,
    TimeProvider timeProvider
) : ICommandHandler<RecalculateContainerMetricsCommand, int>
{
    public async Task<int> HandleAsync(
        RecalculateContainerMetricsCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(command.BatchSize);

        var marked = await metricsRepository.TakeMarkedContainersAsync(command.BatchSize, cancellationToken);

        if (marked.Count > 0)
        {
            await metricsRepository.RecalculateAsync(marked, timeProvider.GetUtcNow(), cancellationToken);
        }

        return marked.Count;
    }
}
