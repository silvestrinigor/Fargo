using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Events;
using Fargo.Application.Queries.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.Application.DependencyInjection;

public static class EventServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddFargoEventApplication() => services
            .AddFargoQueryHandler<EventsQuery, PagedResult<EventSummaryDto>, EventsQueryHandler>();
    }
}
