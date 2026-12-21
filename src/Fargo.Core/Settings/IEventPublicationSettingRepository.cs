namespace Fargo.Core.Settings;

public interface IEventPublicationSettingRepository
{
    Task<IReadOnlyList<EventPublicationSetting>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<EventPublicationSetting?> GetAsync(string eventType, CancellationToken cancellationToken = default);

    void Add(EventPublicationSetting setting);
}
