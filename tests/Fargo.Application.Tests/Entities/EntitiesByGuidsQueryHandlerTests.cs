using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Entities;
using Fargo.Application.Persistence.Repositories;
using Fargo.Application.Queries.Entities;
using Fargo.Application.Tests.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using NSubstitute;

namespace Fargo.Application.Tests.Entities;

public class EntitiesByGuidsQueryHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IEntityQueryRepository repository = Substitute.For<IEntityQueryRepository>();
    private readonly TestCurrentActor currentActor = new();

    private EntitiesByGuidsQueryHandler CreateHandler()
        => new(ActorTestFactory.Resolver(userRepository), repository, currentActor);

    [Fact]
    public async Task HandleAsync_ForwardsTheGuidsAndTheActorsPartitionAccessToTheRepository()
    {
        var partition = Guid.NewGuid();
        var wanted = new[] { Guid.NewGuid(), Guid.NewGuid() };

        ActorTestFactory.ConfigureUserActor(
            userRepository, currentActor.Guid, permissions: [], partitionAccesses: [partition]);

        repository
            .GetManyInfoByGuidsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<Pagination>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(new PagedResult<EntityDto>([], 0, 1, 50));

        await CreateHandler().HandleAsync(new EntitiesByGuidsQuery(wanted, new Pagination()));

        // The query is scoped to the partitions the actor can reach, like the single-entity lookup.
        await repository.Received(1).GetManyInfoByGuidsAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(g => g != null && g.SequenceEqual(wanted)),
            Arg.Any<Pagination>(),
            Arg.Is<IReadOnlyCollection<Guid>>(p => p != null && p.Contains(partition)),
            Arg.Any<CancellationToken>());
    }
}
