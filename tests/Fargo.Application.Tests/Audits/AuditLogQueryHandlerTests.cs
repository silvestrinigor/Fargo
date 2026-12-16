using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Audits;
using Fargo.Application.Persistence.Repositories;
using Fargo.Application.Queries.Audits;
using Fargo.Application.Tests.Common;
using Fargo.Core.Audits;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using NSubstitute;

namespace Fargo.Application.Tests.Audits;

public class AuditLogQueryHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IAuditLogQueryRepository auditLogQueryRepository = Substitute.For<IAuditLogQueryRepository>();
    private readonly TestCurrentActor currentActor = new();

    private AuditLogsQueryHandler CreateListHandler()
        => new(ActorTestFactory.Resolver(userRepository), auditLogQueryRepository, currentActor);

    private AuditLogSingleQueryHandler CreateSingleHandler()
        => new(ActorTestFactory.Resolver(userRepository), auditLogQueryRepository, currentActor);

    [Fact]
    public async Task List_WhenPermissionMissing_ShouldThrowAndNotQuery()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: []);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateListHandler().HandleAsync(new AuditLogsQuery(new Pagination())));

        await auditLogQueryRepository.DidNotReceiveWithAnyArgs().GetManyInfoAsync(default!, default!);
    }

    [Fact]
    public async Task List_WhenPermitted_ShouldForwardSortAndScope()
    {
        ActorTestFactory.ConfigureUserActor(
            userRepository, currentActor.Guid, permissions: [ActionType.ReadAuditLogs]);

        auditLogQueryRepository.GetManyInfoAsync(
                Arg.Any<Pagination>(),
                Arg.Any<AuditLogAccessScope>(),
                Arg.Any<Guid?>(),
                Arg.Any<ActorType?>(),
                Arg.Any<AuditLogType?>(),
                Arg.Any<AuditSourceType?>(),
                Arg.Any<DateTimeOffset?>(),
                Arg.Any<DateTimeOffset?>(),
                Arg.Any<Sort?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new PagedResult<AuditLogDto>([], 0, 1, 10)));

        var sort = new Sort("occurredat", SortDirection.Ascending);

        await CreateListHandler().HandleAsync(new AuditLogsQuery(new Pagination(), Sort: sort));

        await auditLogQueryRepository.Received(1).GetManyInfoAsync(
            Arg.Any<Pagination>(),
            Arg.Is<AuditLogAccessScope>(s => s != null && s.SelfActorGuid == currentActor.Guid),
            Arg.Any<Guid?>(),
            Arg.Any<ActorType?>(),
            Arg.Any<AuditLogType?>(),
            Arg.Any<AuditSourceType?>(),
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<DateTimeOffset?>(),
            sort,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Single_WhenPermissionMissing_ShouldThrowAndNotQuery()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, permissions: []);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateSingleHandler().HandleAsync(new AuditLogSingleQuery(Guid.NewGuid())));

        await auditLogQueryRepository.DidNotReceiveWithAnyArgs().GetInfoByGuidAsync(default, default!);
    }

    [Fact]
    public async Task Single_WhenPermitted_ShouldReturnRepositoryResult()
    {
        ActorTestFactory.ConfigureUserActor(
            userRepository, currentActor.Guid, permissions: [ActionType.ReadAuditLogs]);

        auditLogQueryRepository.GetInfoByGuidAsync(
                Arg.Any<Guid>(), Arg.Any<AuditLogAccessScope>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AuditLogDto?>(null));

        var result = await CreateSingleHandler().HandleAsync(new AuditLogSingleQuery(Guid.NewGuid()));

        Assert.Null(result);
    }
}
