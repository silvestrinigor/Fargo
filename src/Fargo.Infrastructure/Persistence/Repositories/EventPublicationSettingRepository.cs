using Fargo.Core.Settings;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class EventPublicationSettingRepository(FargoDbContext context) : IEventPublicationSettingRepository
{
    public async Task<IReadOnlyList<EventPublicationSetting>> GetAllAsync(CancellationToken cancellationToken = default)
        => await context.EventPublicationSettings.AsNoTracking().ToListAsync(cancellationToken);

    public Task<EventPublicationSetting?> GetAsync(string eventType, CancellationToken cancellationToken = default)
        => context.EventPublicationSettings.SingleOrDefaultAsync(x => x.EventType == eventType, cancellationToken);

    public void Add(EventPublicationSetting setting) => context.EventPublicationSettings.Add(setting);
}
