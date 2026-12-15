using Fargo.Application.Commands.Identity;
using Fargo.Application.Dtos.Identity;
using Fargo.Application.Queries.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.Application.DependencyInjection;

public static class IdentityServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddFargoIdentityApplication() => services
        .AddFargoCommandHandler<IdentityLoginCommand, IdentityAuthResultDto, IdentityLoginCommandHandler>()
        .AddFargoCommandHandler<IdentityLogoutCommand, IdentityLogoutCommandHandler>()
        .AddFargoCommandHandler<IdentityRefreshCommand, IdentityAuthResultDto, IdentityRefreshCommandHandler>()
        .AddFargoCommandHandler<IdentityPasswordChangeCommand, IdentityPasswordChangeCommandHandler>()
        .AddFargoCommandHandler<ServiceTokenCommand, ServiceTokenResultDto, ServiceTokenCommandHandler>()
        .AddFargoQueryHandler<IdentityAccessQuery, IdentityAccessDto, IdentityAccessQueryHandler>()
        .AddFargoQueryHandler<IdentityMeQuery, IdentityMeDto, IdentityMeQueryHandler>();
    }
}
