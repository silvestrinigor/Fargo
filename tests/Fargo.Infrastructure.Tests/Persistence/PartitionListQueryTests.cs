using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Partitions;
using Fargo.Core.Common;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The partition list was already flat; this keeps it from reading anything but the partition's own columns.
/// </summary>
public class PartitionListQueryTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Projection_ShouldNotReadAnotherTable()
    {
        await using var context = postgres.CreateContext();

        var sql = context.Partitions.Select(PartitionDtoMappings.Projection).ToQueryString();

        // The one join is to the base table every entity shares.
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(sql, "JOIN"));
        Assert.Contains("JOIN partitions", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetManyInfo_WithGuids_ReturnsOnlyThosePartitions()
    {
        Partition wanted;
        Partition other;

        await using (var context = postgres.CreateContext())
        {
            var global = await context.Partitions.FirstOrDefaultAsync(
                p => p.Guid == FargoCoreWellKnowGuids.GlobalPartitionGuid);

            if (global is null)
            {
                global = Partition.CreateGlobalPartition(new Name("global"));
                context.Partitions.Add(global);
            }

            wanted = Partition.CreatePartition(new Name($"Wanted {Guid.NewGuid()}"), global);
            other = Partition.CreatePartition(new Name($"Other {Guid.NewGuid()}"), global);
            context.Partitions.AddRange(wanted, other);

            await context.SaveChangesAsync();
        }

        await using var read = postgres.CreateContext();
        var repository = new PartitionRepository(read);

        var result = await repository.GetManyInfo(
            new Pagination(new Page(1), new Limit(50)),
            childOfAnyOfThesePartitions: null,
            sort: null,
            search: null,
            guids: [wanted.Guid]);

        var guids = result.Items.Select(p => p.Guid).ToList();

        Assert.Contains(wanted.Guid, guids);
        Assert.DoesNotContain(other.Guid, guids);
    }
}
