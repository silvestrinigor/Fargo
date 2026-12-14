using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The migration that split the jsonb measurements into a value and a unit column was edited by hand to copy the data,
/// so both directions are checked against a database that already holds measurements.
/// </summary>
public sealed class DefinedMeasurementUnitsMigrationTests : IAsyncLifetime
{
    private const string BeforeMigration = "20261201184506_AddOutboxActorGuid";

    // Later migrations change the measurement columns, so the checks run right after this one.
    private const string UnitsMigration = "20261201201641_DefinedMeasurementUnits";

    private static readonly Guid Widget = Guid.Parse("6f2b0c1e-0000-4000-8000-0000000000a1");

    private static readonly Guid Crate = Guid.Parse("6f2b0c1e-0000-4000-8000-0000000000a2");

    private readonly PostgresFixture postgres = new();

    public Task InitializeAsync() => postgres.StartWithoutMigratingAsync();

    public Task DisposeAsync() => postgres.DisposeAsync();

    private static async Task SeedAsync(DbContext context, string widgetMassUnit)
    {
        // The interpolated values are this test's own constants. ExecuteSqlRaw formats the text, so the jsonb values are
        // built with jsonb_build_object instead of literals with braces.
#pragma warning disable EF1002
        await context.Database.ExecuteSqlRawAsync(
            $$"""
            INSERT INTO entities (guid, entity_type) VALUES ('{{Widget}}', 0), ('{{Crate}}', 0);

            INSERT INTO articles (guid, article_type, tracking_mode, is_active, name, description, mass)
            VALUES ('{{Widget}}', 1, 1, true, 'Widget', '', jsonb_build_object('value', 2.5, 'unit', '{{widgetMassUnit}}')),
                   ('{{Crate}}', 5, 1, true, 'Crate', '', NULL);

            INSERT INTO article_dimensions (article_guid, x, y, z)
            VALUES ('{{Widget}}', jsonb_build_object('value', 10, 'unit', 'cm'), jsonb_build_object('value', 2, 'unit', 'in'), NULL);

            INSERT INTO article_containers (article_guid, max_mass)
            VALUES ('{{Crate}}', jsonb_build_object('value', 30, 'unit', 'lb'));
            """);
#pragma warning restore EF1002
    }

    private static async Task<List<double>> QueryDoublesAsync(DbContext context, string sql)
        => await context.Database.SqlQueryRaw<double>(sql).ToListAsync();

    [Fact]
    public async Task Migration_ShouldSplitTheMeasurementsAndComputeTheBaseUnitAndBack()
    {
        await using var context = postgres.CreateContext();
        var migrator = context.GetService<IMigrator>();

        await migrator.MigrateAsync(BeforeMigration);

        await SeedAsync(context, "KG");

        await migrator.MigrateAsync(UnitsMigration);

        Assert.Equal([2.5, 3, 2500], await QueryDoublesAsync(context,
            $"SELECT unnest(ARRAY[mass_value, mass_unit::double precision, mass_in_grams]) AS \"Value\" FROM articles WHERE guid = '{Widget}'"));
        Assert.Equal([100, 50.8], await QueryDoublesAsync(context,
            $"SELECT unnest(ARRAY[x_in_millimeters, y_in_millimeters]) AS \"Value\" FROM article_dimensions WHERE article_guid = '{Widget}'"));
        Assert.Equal([30, 6], await QueryDoublesAsync(context,
            $"SELECT unnest(ARRAY[max_mass_value, max_mass_unit::double precision]) AS \"Value\" FROM article_containers WHERE article_guid = '{Crate}'"));

        await migrator.MigrateAsync(BeforeMigration);

        Assert.Equal([2.5], await QueryDoublesAsync(context,
            $"SELECT (mass->>'value')::double precision AS \"Value\" FROM articles WHERE guid = '{Widget}' AND mass->>'unit' = 'kg'"));
        Assert.Equal([30], await QueryDoublesAsync(context,
            $"SELECT (max_mass->>'value')::double precision AS \"Value\" FROM article_containers WHERE article_guid = '{Crate}' AND max_mass->>'unit' = 'lb'"));
    }

    [Fact]
    public async Task Migration_WithAnUnsupportedUnit_ShouldFailAndNameIt()
    {
        await using var context = postgres.CreateContext();
        var migrator = context.GetService<IMigrator>();

        await migrator.MigrateAsync(BeforeMigration);

        await SeedAsync(context, "st");

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => migrator.MigrateAsync(UnitsMigration));

        Assert.Contains("articles.mass: st", exception.ToString());
    }
}
