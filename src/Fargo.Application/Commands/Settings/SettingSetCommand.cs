using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Settings;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Events;
using Fargo.Core.Settings;

namespace Fargo.Application.Commands.Settings;

public sealed record SettingSetCommand(SettingKey Key, SettingSetDto Set) : ICommand;

/// <remarks>
/// Requires <see cref="ActionType.EditSettings"/>. A value that would make the next retention run delete existing data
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

        actor.ThrowIfPermissionDenied(ActionType.EditSettings);

        var set = command.Set;

        Setting.ValidateScope(command.Key, set.Scope);

        var existing = await settingRepository.GetAsync(command.Key, set.Scope, cancellationToken);

        if (set.Value is not { } value)
        {
            if (existing is not null)
            {
                settingRepository.Remove(existing);
            }

            return;
        }

        Setting.Validate(command.Key, set.Scope, value);

        var now = timeProvider.GetUtcNow();

        if (!set.AcknowledgeDataLoss && await WouldDeleteDataAsync(command.Key, set.Scope, now - value, cancellationToken))
        {
            throw new FargoApplicationException(
                $"Data older than {value.TotalDays:0.##} days exists and the next retention run deletes it. "
                + "Set acknowledgeDataLoss to true to confirm.",
                FargoErrorType.InvalidOperation);
        }

        if (existing is null)
        {
            settingRepository.Add(Setting.New(command.Key, set.Scope, value, now, actor.Guid));
        }
        else
        {
            existing.Change(value, now, actor.Guid);
        }
    }

    private async Task<bool> WouldDeleteDataAsync(
        SettingKey key,
        EventType? scope,
        DateTimeOffset cutoff,
        CancellationToken cancellationToken)
    {
        if (key == SettingKey.AuditLogRetention)
        {
            return await retentionRepository.AnyAuditLogBeforeAsync(cutoff, cancellationToken);
        }

        IReadOnlyCollection<EventType> affected;

        if (scope is { } eventType)
        {
            affected = [eventType];
        }
        else
        {
            // The general value applies only to the kinds of event without their own value.
            var settings = await settingRepository.GetAllAsync(cancellationToken);

            var scoped = settings
                .Where(s => s.Key == SettingKey.EventRetention && s.Scope is not null)
                .Select(s => s.Scope!.Value)
                .ToHashSet();

            affected = [.. Enum.GetValues<EventType>().Where(t => !scoped.Contains(t))];
        }

        return affected.Count > 0 && await retentionRepository.AnyEventBeforeAsync(affected, cutoff, cancellationToken);
    }
}
