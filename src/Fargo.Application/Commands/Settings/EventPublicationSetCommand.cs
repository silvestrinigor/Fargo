using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Settings;
using Fargo.Application.IntegrationEvents;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Settings;

namespace Fargo.Application.Commands.Settings;

public sealed record EventPublicationSetCommand(string EventType, EventPublicationSetDto Set) : ICommand;

public sealed class EventPublicationSetCommandHandler(
    IActorRepository actorRepository,
    IEventPublicationSettingRepository repository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<EventPublicationSetCommand>
{
    public async Task HandleAsync(EventPublicationSetCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);
        actor.ThrowIfPermissionDenied(ActionType.EditSystem);

        if (!IntegrationEventTypes.All.Contains(command.EventType, StringComparer.Ordinal))
        {
            throw new FargoApplicationException(
                FargoErrorCodes.SettingEventTypeUnknown,
                $"The integration event type '{command.EventType}' is unknown.",
                FargoErrorType.InvalidOperation);
        }

        var existing = await repository.GetAsync(command.EventType, cancellationToken);
        var now = timeProvider.GetUtcNow();

        if (existing is null)
        {
            repository.Add(EventPublicationSetting.New(command.EventType, command.Set.IsEnabled, now, actor.Guid));
        }
        else
        {
            existing.Change(command.Set.IsEnabled, now, actor.Guid);
        }
    }
}
