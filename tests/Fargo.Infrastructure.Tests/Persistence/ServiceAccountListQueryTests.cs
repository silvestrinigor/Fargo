using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.ServiceAccounts;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Identity.Credentials;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The service account list returns the account's own columns, so its query does not read the permissions or
/// partitions; those come only from the get-by-guid query.
/// </summary>
public class ServiceAccountListQueryTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await using var context = postgres.CreateContext();

        if (!await context.Partitions.AnyAsync(p => p.Guid == FargoCoreWellKnowGuids.GlobalPartitionGuid))
        {
            context.Partitions.Add(Partition.CreateGlobalPartition(new Name("global")));

            await context.SaveChangesAsync();
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task SummaryProjection_ShouldNotReadTheCollections()
    {
        await using var context = postgres.CreateContext();

        var sql = context.ServiceAccounts.Select(ServiceAccountSummaryDtoMappings.Projection).ToQueryString();

        foreach (var fragment in new[] { "partition", "permission" })
        {
            Assert.DoesNotContain(fragment, sql, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task GetManyInfo_ShouldReturnTheSummaryOfEachServiceAccount()
    {
        var clientId = new Nameid($"svc-{Guid.NewGuid():N}"[..20]);
        var actor = Actor.NewServiceAccount(clientId, new PasswordHash("hash"));

        await using (var context = postgres.CreateContext())
        {
            context.Actors.Add(actor);

            await context.SaveChangesAsync();
        }

        await using var readContext = postgres.CreateContext();

        var page = await new ServiceAccountRepository(readContext).GetManyInfoAsync(
            new Pagination(new Page(1), new Limit(500)));

        var summary = Assert.Single(page.Items, s => s.Guid == actor.Guid);

        Assert.Equal(clientId.Value, summary.ClientId);
        Assert.True(summary.IsActive);
    }
}
