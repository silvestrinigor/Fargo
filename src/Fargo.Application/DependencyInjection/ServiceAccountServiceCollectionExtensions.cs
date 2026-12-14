using Fargo.Application.Commands.ServiceAccounts;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.ServiceAccounts;
using Fargo.Application.Queries.ServiceAccounts;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.Application.DependencyInjection;

public static class ServiceAccountServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddFargoServiceAccountApplication() => services
        .AddFargoCommandHandler<ServiceAccountCreateCommand, ServiceAccountCreatedDto, ServiceAccountCreateCommandHandler>()
        .AddFargoCommandHandler<ServiceAccountUpdateCommand, ServiceAccountUpdateCommandHandler>()
        .AddFargoCommandHandler<ServiceAccountSetActiveCommand, ServiceAccountSetActiveCommandHandler>()
        .AddFargoCommandHandler<ServiceAccountSetPermissionsCommand, ServiceAccountSetPermissionsCommandHandler>()
        .AddFargoCommandHandler<ServiceAccountSetPartitionsCommand, ServiceAccountSetPartitionsCommandHandler>()
        .AddFargoCommandHandler<ServiceAccountRotateSecretCommand, ServiceAccountCreatedDto, ServiceAccountRotateSecretCommandHandler>()
        .AddFargoCommandHandler<ServiceAccountDeleteCommand, ServiceAccountDeleteCommandHandler>()
        .AddFargoQueryHandler<ServiceAccountSingleQuery, ServiceAccountDto?, ServiceAccountSingleQueryHandler>()
        .AddFargoQueryHandler<ServiceAccountsQuery, PagedResult<ServiceAccountSummaryDto>, ServiceAccountsQueryHandler>()
        .AddFargoQueryHandler<ServiceAccountEventsQuery, PagedResult<ServiceAccountEventDto>, ServiceAccountEventsQueryHandler>();
    }
}
