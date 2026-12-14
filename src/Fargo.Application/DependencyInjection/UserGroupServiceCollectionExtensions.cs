using Fargo.Application.Commands.UserGroups;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.UserGroups;
using Fargo.Application.Queries.UserGroups;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.Application.DependencyInjection;

public static class UserGroupServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddFargoUserGroupApplication() => services
        .AddFargoCommandHandler<UserGroupCreateCommand, Guid, UserGroupCreateCommandHandler>()
        .AddFargoCommandHandler<UserGroupUpdateCommand, UserGroupUpdateCommandHandler>()
        .AddFargoCommandHandler<UserGroupSetActiveCommand, UserGroupSetActiveCommandHandler>()
        .AddFargoCommandHandler<UserGroupSetPermissionsCommand, UserGroupSetPermissionsCommandHandler>()
        .AddFargoCommandHandler<UserGroupSetPartitionsCommand, UserGroupSetPartitionsCommandHandler>()
        .AddFargoCommandHandler<UserGroupSetParentCommand, UserGroupSetParentCommandHandler>()
        .AddFargoCommandHandler<UserGroupRemoveParentCommand, UserGroupRemoveParentCommandHandler>()
        .AddFargoCommandHandler<UserGroupDeleteCommand, UserGroupDeleteCommandHandler>()
        .AddFargoQueryHandler<UserGroupSingleQuery, UserGroupDto?, UserGroupSingleQueryHandler>()
        .AddFargoQueryHandler<UserGroupsQuery, PagedResult<UserGroupSummaryDto>, UserGroupsQueryHandler>()
        .AddFargoQueryHandler<UserGroupEventsQuery, PagedResult<UserGroupEventDto>, UserGroupEventsQueryHandler>();
    }
}
