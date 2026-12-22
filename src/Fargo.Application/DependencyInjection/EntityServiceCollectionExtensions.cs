using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Entities;
using Fargo.Application.Queries.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.Application.DependencyInjection;

public static class EntityServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddFargoEntityApplication() => services
        .AddFargoQueryHandler<EntitySingleQuery, EntityDto?, EntitySingleQueryHandler>()
        .AddFargoQueryHandler<EntitiesByGuidsQuery, PagedResult<EntityDto>, EntitiesByGuidsQueryHandler>();
    }
}
