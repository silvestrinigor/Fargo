namespace Fargo.Core.Settings;

public interface ISettingRepository
{
    Task<IReadOnlyList<Setting>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<Setting?> GetAsync(SettingKey key, Events.EventType? scope, CancellationToken cancellationToken = default);

    void Add(Setting setting);

    void Remove(Setting setting);
}
