using Fargo.Core.Entities.Articles;
using Fargo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.Infrastructure.Tests.Persistence;

public class ArticleModelTests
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

    [Fact]
    public void IsActive_DefaultsToTrueInTheDatabaseButIsAlwaysSentExplicitly()
    {
        var property = RelationalModel().FindEntityType(typeof(Article))!.FindProperty(nameof(Article.IsActive))!;

        // The default keeps existing rows active when the column is added. Never-generated makes EF write an
        // explicit false instead of replacing it with the default.
        Assert.Equal(true, property.GetDefaultValue());
        Assert.Equal(ValueGenerated.Never, property.ValueGenerated);
    }

    [Fact]
    public void UnitValueScore_HasACheckConstraintForTheAllowedRange()
    {
        var constraint = RelationalModel().FindEntityType(typeof(Article))!.GetCheckConstraints()
            .Single(c => c.Name == "ck_articles_unit_value_score");

        Assert.Contains("BETWEEN 1 AND 10", constraint.Sql);
    }
}