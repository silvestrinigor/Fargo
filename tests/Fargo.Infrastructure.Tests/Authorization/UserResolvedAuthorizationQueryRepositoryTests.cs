using Fargo.Application.Dtos.Users;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Entities.UserGroups;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Tests.Authorization;

public sealed class UserResolvedAuthorizationQueryRepositoryTests(PostgresFixture postgres)
    : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task GetAsync_ShouldResolveDirectAndGroupRulesWithSourceDetail()
    {
        Guid userGuid;
        Guid groupGuid;

        await using (var context = postgres.CreateContext())
        {
            var global = await context.Partitions.SingleOrDefaultAsync(x => x.Guid == FargoCoreWellKnowGuids.GlobalPartitionGuid);
            if (global is null)
            {
                global = Partition.CreateGlobalPartition(new Name($"global-{Guid.NewGuid():N}"[..20]));
                context.Partitions.Add(global);
            }

            var actor = Actor.NewUser(new Nameid($"resolved-{Guid.NewGuid():N}"[..20]));
            actor.AddPermission(ActionType.CreateArticle, isDenied: true);
            actor.AddPartitionAccess(global, PartitionAccessType.Read);

            var group = UserGroup.CreateUserGroup(new Nameid($"group-{Guid.NewGuid():N}"[..20]));
            group.AddPermission(ActionType.CreateArticle);
            group.AddPartitionAccess(global, PartitionAccessType.ReadAndWrite);
            actor.User!.AddUserGroup(group);

            context.Actors.Add(actor);
            context.UserGroups.Add(group);
            await context.SaveChangesAsync();

            userGuid = actor.Guid;
            groupGuid = group.Guid;
        }

        await using (var context = postgres.CreateContext())
        {
            var result = await new UserResolvedAuthorizationQueryRepository(context).GetAsync(
                userGuid, [FargoCoreWellKnowGuids.GlobalPartitionGuid]);

            Assert.NotNull(result);
            var permission = Assert.Single(result!.Permissions, x => x.Permission == ActionType.CreateArticle);
            Assert.Equal(AuthorizationState.Denied, permission.DirectState);
            Assert.Equal(AuthorizationState.Denied, permission.EffectiveState);
            Assert.Contains(permission.Sources, x => x.UserGroupGuid == groupGuid && x.State == AuthorizationState.Granted);

            var access = Assert.Single(result.PartitionAccesses);
            Assert.Equal(AuthorizationState.Granted, access.DirectState);
            Assert.Equal(PartitionAccessType.Read, access.EffectiveAccessType);
            Assert.False(access.IsImplicit);
            Assert.Contains(access.Sources, x => x.UserGroupGuid == groupGuid && x.AccessType == PartitionAccessType.ReadAndWrite);
        }
    }
}
