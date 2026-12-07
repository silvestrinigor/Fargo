using Fargo.Core.Entities.Articles;
using Fargo.Core.Events;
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

    [Fact]
    public void ArticleItemEvents_AreDeletedWithTheirArticle()
    {
        var foreignKey = RelationalModel().FindEntityType(typeof(ArticleItemEvent))!
            .GetForeignKeys()
            .Single(fk => fk.PrincipalEntityType.ClrType == typeof(Article));

        Assert.Equal(DeleteBehavior.Cascade, foreignKey.DeleteBehavior);
    }

    [Fact]
    public void EventActors_AreNotForeignKeys()
    {
        var model = RelationalModel();

        // The event stays when the actor is deleted, so nothing may reference the actor.
        Assert.DoesNotContain(
            model.FindEntityType(typeof(Event))!.GetForeignKeys(),
            fk => fk.Properties.Any(p => p.Name == nameof(Event.ActorGuid)));
        Assert.DoesNotContain(
            model.FindEntityType(typeof(ArticleItemEvent))!.GetForeignKeys(),
            fk => fk.Properties.Any(p => p.Name == nameof(Event.ActorGuid)));
    }

    [Fact]
    public void ArticleEvents_AreDeletedWithTheirArticle()
    {
        var foreignKey = RelationalModel().FindEntityType(typeof(ArticleEvent))!
            .GetForeignKeys()
            .Single(fk => fk.PrincipalEntityType.ClrType == typeof(Article));

        Assert.Equal(DeleteBehavior.Cascade, foreignKey.DeleteBehavior);
    }

    [Fact]
    public void ArticleEvents_ChangedFieldsIsATextArray()
    {
        var property = RelationalModel().FindEntityType(typeof(ArticleEvent))!.FindProperty(nameof(ArticleEvent.ChangedFields))!;

        Assert.Equal("text[]", property.GetColumnType());
    }
}
