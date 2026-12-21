using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Dtos.Settings;
using Fargo.Application.Exceptions.Settings;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Events;
using Fargo.Core.Settings;

namespace Fargo.Application.Commands.Settings;

public sealed record SettingSetCommand(SettingKey Key, SettingSetDto Set) : ICommand;

/// <remarks>
/// Requires <see cref="ActionType.EditSystem"/>. A value that would make the next retention run delete existing data
/// needs <see cref="SettingSetDto.AcknowledgeDataLoss"/>. Turning a setting off never deletes anything.
/// </remarks>
public sealed class SettingSetCommandHandler(
    IActorRepository actorRepository,
    ISettingRepository settingRepository,
    IRetentionRepository retentionRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<SettingSetCommand>
{
    public async Task HandleAsync(SettingSetCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.EditSystem);

        var set = command.Set;

        Setting.ValidateScope(command.Key, null);

        var existing = await settingRepository.GetAsync(command.Key, null, cancellationToken);

        if (set.Value is not { } value)
        {
            if (existing is not null)
            {
                settingRepository.Remove(existing);
            }

            return;
        }

        Setting.Validate(command.Key, null, value);

        var now = timeProvider.GetUtcNow();

        if (!set.AcknowledgeDataLoss && await WouldDeleteDataAsync(command.Key, now - value, cancellationToken))
        {
            throw new SettingDataLossNotAcknowledgedFargoApplicationException(value);
        }

        if (existing is null)
        {
            settingRepository.Add(Setting.New(command.Key, null, value, now, actor.Guid));
        }
        else
        {
            existing.Change(value, now, actor.Guid);
        }
    }

    private async Task<bool> WouldDeleteDataAsync(
        SettingKey key,
        DateTimeOffset cutoff,
        CancellationToken cancellationToken)
        => key switch
        {
            SettingKey.AuditLogRetention => await retentionRepository.AnyAuditLogBeforeAsync(cutoff, cancellationToken),
            SettingKey.StockEventRetention => await retentionRepository.AnyEventBeforeAsync([EventType.Stock], cutoff, cancellationToken),
            _ => false,
        };
}
