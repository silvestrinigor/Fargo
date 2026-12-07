using Fargo.Core.Entities.Articles;
using Fargo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Fargo.Infrastructure.Tests.Persistence;

public class MeasurementModelTests
{
    // Builds the PostgreSQL model without opening a connection.
    private static IModel RelationalModel()
    {
        var options = new DbContextOptionsBuilder<FargoDbContext>()
            .UseNpgsql("Host=localhost;Database=model-only")
            .UseSnakeCaseNamingConvention()
            .Options;

        using var context = new FargoDbContext(options);

        return context.GetService<IDesignTimeModel>().Model;
    }

    public static TheoryData<Type, string, string, string> Measurements => new()
    {
        { typeof(Article), "mass", "unit_mass_types", "mass_in_grams" },
        { typeof(ArticleContainer), "max_mass", "unit_mass_types", "max_mass_in_grams" },
        { typeof(ArticleDimension), "x", "unit_length_types", "x_in_millimeters" },
        { typeof(ArticleDimension), "y", "unit_length_types", "y_in_millimeters" },
        { typeof(ArticleDimension), "z", "unit_length_types", "z_in_millimeters" },
    };

    [Theory]
    [MemberData(nameof(Measurements))]
    public void Measurements_AreAValueAUnitAndAGeneratedBaseUnitColumn(Type entityType, string column, string unitTable, string baseColumn)
    {
        var entity = RelationalModel().FindEntityType(entityType)!;
        var columns = entity.GetProperties().ToDictionary(p => p.GetColumnName(), p => p);

        Assert.Equal("double precision", columns[column + "_value"].GetColumnType());
        Assert.Equal("smallint", columns[column + "_unit"].GetColumnType());
        Assert.True(columns[baseColumn].GetIsStored());
        Assert.StartsWith($"CASE {column}_unit", columns[baseColumn].GetComputedColumnSql());
        Assert.DoesNotContain(column, columns.Keys);

        var foreignKey = entity.GetForeignKeys().Single(fk => fk.Properties.Single().GetColumnName() == column + "_unit");
        Assert.Equal(unitTable, foreignKey.PrincipalEntityType.GetTableName());
    }
}
