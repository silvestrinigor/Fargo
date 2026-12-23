using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Articles;
using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;
using UnitsNet;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The article list returns the article's own columns, so its query reads one table; the dimension, partitions and the
/// variation, pack, kit and container parts come only from the get-by-guid query.
/// </summary>
public class ArticleListQueryTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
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
    public async Task SummaryProjection_ShouldReadOnlyTheArticleTable()
    {
        await using var context = postgres.CreateContext();

        var sql = context.Articles.Select(ArticleSummaryDtoMapping.Projection).ToQueryString();

        // The one join is to the base table every entity shares; none reaches a child table.
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(sql, "JOIN"));
        Assert.Contains("JOIN articles", sql, StringComparison.OrdinalIgnoreCase);

        foreach (var table in new[] { "article_dimensions", "article_partitions", "article_variations", "article_packs", "article_kit_components", "article_containers" })
        {
            Assert.DoesNotContain(table, sql, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task GetManyInfo_ShouldReturnTheSummaryOfEachArticle()
    {
        var name = new Name($"List widget {Guid.NewGuid()}");
        var article = Article.NewArticle(name, ArticleTrackingMode.Event);
        article.Description = new Description("for the list");
        article.SetMetrics(Mass.FromKilograms(2), Length.FromCentimeters(10), null, null);

        await using (var context = postgres.CreateContext())
        {
            context.Articles.Add(article);

            await context.SaveChangesAsync();
        }

        await using var readContext = postgres.CreateContext();

        var page = await new ArticleRepository(readContext).GetManyInfoOrderedByGuidAsync(
            new Pagination(new Page(1), new Limit(50)),
            search: name.Value);

        var summary = Assert.Single(page.Items);

        Assert.Equal(article.Guid, summary.Guid);
        Assert.Equal(name, summary.Name);
        Assert.Equal(ArticleTrackingMode.Event, summary.TrackingMode);
        Assert.Equal(ArticleType.Default, summary.ArticleType);
        Assert.True(summary.IsActive);
        Assert.Equal(1, page.TotalCount);
    }

    [Fact]
    public async Task GetManyInfo_ShouldMatchByFullGuid()
    {
        var article = Article.NewArticle(new Name($"Guid search {Guid.NewGuid()}"));

        await using (var context = postgres.CreateContext())
        {
            context.Articles.Add(article);

            await context.SaveChangesAsync();
        }

        await using var readContext = postgres.CreateContext();

        var page = await new ArticleRepository(readContext).GetManyInfoOrderedByGuidAsync(
            new Pagination(new Page(1), new Limit(50)),
            search: article.Guid.ToString());

        var summary = Assert.Single(page.Items);
        Assert.Equal(article.Guid, summary.Guid);
    }

    [Fact]
    public async Task GetManyInfo_ShouldMatchByExternalId()
    {
        var externalId = $"EXT-{Guid.NewGuid():N}";
        var article = Article.NewArticle(new Name($"Ext search {Guid.NewGuid()}"));
        article.ExternalId = new ExternalId(externalId);

        await using (var context = postgres.CreateContext())
        {
            context.Articles.Add(article);

            await context.SaveChangesAsync();
        }

        await using var readContext = postgres.CreateContext();

        var page = await new ArticleRepository(readContext).GetManyInfoOrderedByGuidAsync(
            new Pagination(new Page(1), new Limit(50)),
            search: externalId);

        var summary = Assert.Single(page.Items);
        Assert.Equal(article.Guid, summary.Guid);
    }

    [Fact]
    public async Task GetManyInfo_ShouldMatchAnExternalIdThatIsItselfAGuid()
    {
        // The search term is a GUID, but it is this article's external id, not its primary key. The external-id
        // text match still runs, so the article is found even though no entity has that primary GUID.
        var externalGuid = Guid.NewGuid();
        var article = Article.NewArticle(new Name($"Ext guid search {Guid.NewGuid()}"));
        article.ExternalId = new ExternalId(externalGuid.ToString());

        await using (var context = postgres.CreateContext())
        {
            context.Articles.Add(article);

            await context.SaveChangesAsync();
        }

        await using var readContext = postgres.CreateContext();

        var page = await new ArticleRepository(readContext).GetManyInfoOrderedByGuidAsync(
            new Pagination(new Page(1), new Limit(50)),
            search: externalGuid.ToString());

        var summary = Assert.Single(page.Items);
        Assert.Equal(article.Guid, summary.Guid);
    }
}
