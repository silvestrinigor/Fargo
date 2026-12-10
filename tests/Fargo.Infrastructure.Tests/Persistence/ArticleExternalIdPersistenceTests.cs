using Fargo.Application.Common.Paging;
using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The article list filters by an exact external id, checked against PostgreSQL because ordered paging over the
/// article hierarchy is not supported by the InMemory provider.
/// </summary>
public class ArticleExternalIdPersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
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
    public async Task GetManyInfo_WithExternalId_ShouldReturnOnlyTheArticleWithThatExactId()
    {
        var suffix = Guid.NewGuid().ToString("N")[..12];
        var wanted = new ExternalId($"wanted-{suffix}");
        var other = new ExternalId($"wanted-{suffix}-other");

        await using var context = postgres.CreateContext();
        var withId = Article.NewArticle(new Name($"With id {suffix}"));
        withId.ExternalId = wanted;
        var withOtherId = Article.NewArticle(new Name($"With other id {suffix}"));
        withOtherId.ExternalId = other;
        var withoutId = Article.NewArticle(new Name($"Without id {suffix}"));

        context.Articles.AddRange(withId, withOtherId, withoutId);

        await context.SaveChangesAsync();

        var repository = new ArticleRepository(context);

        var found = await repository.GetManyInfoOrderedByGuidAsync(new Pagination(), externalId: wanted);
        var missing = await repository.GetManyInfoOrderedByGuidAsync(
            new Pagination(),
            externalId: new ExternalId($"missing-{suffix}"));

        var article = Assert.Single(found.Items);
        Assert.Equal(withId.Guid, article.Guid);
        Assert.Equal(1, found.TotalCount);
        Assert.Empty(missing.Items);
    }
}