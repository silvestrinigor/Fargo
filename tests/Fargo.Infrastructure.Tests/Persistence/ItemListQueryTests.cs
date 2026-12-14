using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Items;
using Fargo.Core.Common;
using Fargo.Core.Entities.Partitions;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The item list returns the item's own columns, so its query does not read the partitions; those and the
/// lost-container flag come only from the get-by-guid query.
/// </summary>
public class ItemListQueryTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await using var context = postgres.CreateContext();

        if (!await context.Partitions.AnyAsync(p => p.Guid == FargoCoreWellKnowGuids.GlobalPartitionGuid))
        {
            context.Partitions.Add(Partition.CreateGlobalPartition(new Fargo.Core.Informations.Name("global")));

            await context.SaveChangesAsync();
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task SummaryProjection_ShouldNotReadThePartitions()
    {
        await using var context = postgres.CreateContext();

        var sql = context.Items.Select(ItemSummaryDtoMappings.Projection).ToQueryString();

        Assert.DoesNotContain("partition", sql, StringComparison.OrdinalIgnoreCase);
    }
}
