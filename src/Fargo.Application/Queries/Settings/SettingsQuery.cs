using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Dtos.Settings;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Settings;

namespace Fargo.Application.Queries.Settings;

/// <param name="Key">Only the values of this key. <see langword="null"/> returns every value.</param>
public sealed record SettingsQuery(SettingKey? Key = null) : IQuery<IReadOnlyList<SettingDto>>;

/// <remarks>
/// Requires <see cref="ActionType.ReadSettings"/>. Settings are global, so no partition applies. A key that is off has
/// no entry.
/// </remarks>
public sealed class SettingsQueryHandler(
    IActorRepository actorRepository,
    ISettingRepository settingRepository,
    ICurrentActor currentActor
) : IQueryHandler<SettingsQuery, IReadOnlyList<SettingDto>>
{
    public async Task<IReadOnlyList<SettingDto>> HandleAsync(SettingsQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadSettings);

        var settings = await settingRepository.GetAllAsync(cancellationToken);

        return [.. settings
            .Where(s => query.Key is null || s.Key == query.Key)
            .OrderBy(s => s.Key)
            .ThenBy(s => s.Scope.HasValue)
            .ThenBy(s => s.Scope)
            .Select(s => s.ToDto())];
    }
}
