using Fargo.Core.Events;
using Fargo.Core.Settings;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class SettingRepository(FargoDbContext context) : ISettingRepository
{
    public async Task<IReadOnlyList<Setting>> GetAllAsync(CancellationToken cancellationToken = default)
        => await context.Settings.ToListAsync(cancellationToken);

    public Task<Setting?> GetAsync(SettingKey key, EventType? scope, CancellationToken cancellationToken = default)
        => context.Settings.SingleOrDefaultAsync(s => s.Key == key && s.Scope == scope, cancellationToken);

    public void Add(Setting setting) => context.Settings.Add(setting);

    public void Remove(Setting setting) => context.Settings.Remove(setting);
}
