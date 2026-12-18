using Fargo.Application.Dtos.Partitions;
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
}
