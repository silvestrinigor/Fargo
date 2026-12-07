using Fargo.Core.Entities.Articles;
using Fargo.Core.Events;
using Fargo.Core.Settings;
using Fargo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Fargo.Infrastructure.Tests.Persistence;

public class RetentionModelTests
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
    public void Settings_HaveOneUniqueIndexForTheGeneralValueAndOneForScopedValues()
    {
        var indexes = RelationalModel().FindEntityType(typeof(Setting))!.GetIndexes().Where(i => i.IsUnique).ToList();

        Assert.Contains(indexes, i => i.GetFilter() == "scope IS NULL" && i.Properties.Select(p => p.Name).SequenceEqual(["Key"]));
        Assert.Contains(indexes, i => i.GetFilter() == "scope IS NOT NULL" && i.Properties.Select(p => p.Name).SequenceEqual(["Key", "Scope"]));
    }

    [Fact]
    public void SettingScope_ReferencesTheEventTypes()
    {
        var foreignKey = RelationalModel().FindEntityType(typeof(Setting))!
            .GetForeignKeys()
            .Single(fk => fk.Properties.Single().Name == nameof(Setting.Scope));

        Assert.Equal("event_types", foreignKey.PrincipalEntityType.GetTableName());
        Assert.False(foreignKey.IsRequired);
    }

    [Fact]
    public void Compactions_AreOnePerArticleAndDeletedWithIt()
    {
        var entity = RelationalModel().FindEntityType(typeof(ArticleItemEventCompaction))!;

        Assert.Equal("article_item_event_compactions", entity.GetTableName());
        Assert.Contains(entity.GetIndexes(), i => i.IsUnique && i.Properties.Single().Name == nameof(ArticleItemEventCompaction.ArticleGuid));

        var foreignKey = entity.GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType == typeof(Article));
        Assert.Equal(DeleteBehavior.Cascade, foreignKey.DeleteBehavior);
    }
}
