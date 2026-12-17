using Fargo.Application.Abstractions;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Common;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Items;

/// <summary>
/// Recalculates the stored mass of up to <paramref name="BatchSize"/> containers that something changed in, records the
/// capacity events that follow, and returns how many containers it took. A result equal to the batch size means more
/// may be waiting.
/// </summary>
/// <remarks>
/// <para>
/// A system command, exempt from audit. Implements <see cref="ITransactionalCommand"/>: a failure puts the taken
/// containers back in the queue, and the figures, the bands and the events commit together.
/// </para>
/// <para>
/// A container is in a <see cref="CapacityBand"/> by the total mass inside it, nested containers included. A container
/// with a maximum mass records a <see cref="ItemEvent"/> when it changes band, so the containers that hold one
/// whose figure changed are checked too. A container that has no stored figure yet gets its band as the starting
/// point, without an event.
/// </para>
/// </remarks>
public sealed record RecalculateContainerMetricsCommand(int BatchSize)
    : ICommand<int>, ITransactionalCommand, INonAuditedCommand, ISystemOnlyCommand;

public sealed class RecalculateContainerMetricsCommandHandler(
    IContainerMetricsRepository metricsRepository,
    IItemRepository itemRepository,
    IItemEventRepository containerEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<RecalculateContainerMetricsCommand, int>
{
    /// <summary>
    /// How many levels of containers above a changed one are checked.
    /// </summary>
    public const int MaxAncestorDepth = 32;

    public async Task<int> HandleAsync(
        RecalculateContainerMetricsCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(command.BatchSize);

        var marked = await metricsRepository.TakeMarkedContainersAsync(command.BatchSize, cancellationToken);

        if (marked.Count == 0)
        {
            return 0;
        }

        var now = timeProvider.GetUtcNow();

        // Before the figures are stored: a container without one has no reported band yet.
        var states = (await metricsRepository.GetCapacityStatesAsync(marked, cancellationToken))
            .ToDictionary(s => s.ContainerGuid);

        var changed = await metricsRepository.RecalculateAsync(marked, now, cancellationToken);

        var ancestors = await metricsRepository.GetAncestorsWithMaxMassAsync(changed, MaxAncestorDepth, cancellationToken);

        var others = ancestors.Where(a => !states.ContainsKey(a)).ToList();

        foreach (var state in await metricsRepository.GetCapacityStatesAsync(others, cancellationToken))
        {
            states[state.ContainerGuid] = state;
        }

        await RecordCapacityChangesAsync(states.Values, now, cancellationToken);

        return marked.Count;
    }

    private async Task RecordCapacityChangesAsync(
        IEnumerable<ContainerCapacityState> states,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var reported = new Dictionary<Guid, CapacityBand>();

        foreach (var state in states)
        {
            if (state.MaxMass is not { } maxMass)
            {
                // No maximum, no band: back to none without an event.
                if (state.ReportedBand is { } stale && stale != CapacityBand.None)
                {
                    reported[state.ContainerGuid] = CapacityBand.None;
                }

                continue;
            }

            var contents = await itemRepository.GetContainerContentsAsync(state.ContainerGuid, cancellationToken);

            // Deleted since the queue was taken.
            if (contents is null)
            {
                continue;
            }

            var used = contents.Mass.Total;
            var utilization = used.Grams / maxMass.Grams * 100;

            if (state.ReportedBand is not { } previous)
            {
                // The first figure of the container: its band is where it starts, not a change.
                var start = CapacityBands.Of(utilization);

                if (start != CapacityBand.None)
                {
                    reported[state.ContainerGuid] = start;
                }

                continue;
            }

            var next = CapacityBands.Next(previous, utilization);

            if (next == previous)
            {
                continue;
            }

            var container = await itemRepository.GetByGuidAsync(state.ContainerGuid, cancellationToken);

            if (container is null)
            {
                continue;
            }

            containerEventRepository.Add(ItemEvent.NewCapacityChangedEvent(
                container, previous, next, used.ToUnit(maxMass.Unit), maxMass, now, FargoCoreWellKnowGuids.SystemActorGuid));

            reported[state.ContainerGuid] = next;
        }

        if (reported.Count > 0)
        {
            await metricsRepository.SetReportedBandsAsync(reported, cancellationToken);
        }
    }
}
