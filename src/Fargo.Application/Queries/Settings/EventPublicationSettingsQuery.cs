using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Dtos.Settings;
using Fargo.Application.IntegrationEvents;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Settings;

namespace Fargo.Application.Queries.Settings;

public sealed record EventPublicationSettingsQuery : IQuery<IReadOnlyList<EventPublicationSettingDto>>;

public sealed class EventPublicationSettingsQueryHandler(
    IActorRepository actorRepository,
    IEventPublicationSettingRepository repository,
    ICurrentActor currentActor
) : IQueryHandler<EventPublicationSettingsQuery, IReadOnlyList<EventPublicationSettingDto>>
{
    public async Task<IReadOnlyList<EventPublicationSettingDto>> HandleAsync(
        EventPublicationSettingsQuery query,
        CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);
        actor.ThrowIfPermissionDenied(ActionType.ReadSystem);

        var stored = (await repository.GetAllAsync(cancellationToken))
            .ToDictionary(x => x.EventType, StringComparer.Ordinal);

        return [.. IntegrationEventTypes.All.Select(eventType =>
            stored.TryGetValue(eventType, out var setting)
                ? new EventPublicationSettingDto(eventType, setting.IsEnabled, setting.UpdatedAt, setting.UpdatedByActorGuid)
                : new EventPublicationSettingDto(eventType, true))];
    }
}
