using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.SupplyOrders;
using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Entities.SupplyOrders;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;
using UnitsNet;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The supply order list returns the order's own columns, so its query does not read the partitions or lines; those
/// come only from the get-by-guid query.
/// </summary>
public class SupplyOrderListQueryTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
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
    public async Task SummaryProjection_ShouldNotReadTheCollections()
    {
        await using var context = postgres.CreateContext();

        var sql = context.SupplyOrders.Select(SupplyOrderSummaryDtoMappings.Projection).ToQueryString();

        foreach (var fragment in new[] { "partition", "line" })
        {
            Assert.DoesNotContain(fragment, sql, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task GetManyInfo_ShouldReturnTheSummaryOfEachSupplyOrder()
    {
        var reference = new Name($"PO {Guid.NewGuid()}");
        var createdAt = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var order = SupplyOrder.NewSupplyOrder(reference, createdAt);

        await using (var context = postgres.CreateContext())
        {
            context.SupplyOrders.Add(order);

            await context.SaveChangesAsync();
        }

        await using var readContext = postgres.CreateContext();

        var page = await new SupplyOrderRepository(readContext).GetManyInfoAsync(
            new Pagination(new Page(1), new Limit(50)),
            search: reference.Value);

        var summary = Assert.Single(page.Items);

        Assert.Equal(order.Guid, summary.Guid);
        Assert.Equal(reference, summary.Reference);
        Assert.Equal(SupplyOrderStatus.Draft, summary.Status);
        Assert.Equal(createdAt, summary.CreatedAt);
        Assert.Null(summary.PlacedAt);
    }

    [Fact]
    public async Task GetReceipts_ShouldReturnTheRecordedReceiptsWithTheirLines()
    {
        var createdAt = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var article = Article.NewArticle(new Name($"Sand {Guid.NewGuid()}"), ArticleTrackingMode.Event);
        var containerArticle = Article.NewArticleContainer(new Name($"Dock {Guid.NewGuid()}"));
        var container = Item.CreateItem(containerArticle);

        var order = SupplyOrder.NewSupplyOrder(new Name($"PO {Guid.NewGuid()}"), createdAt);
        order.AddLine(article, Scalar.FromAmount(100));
        order.SetReceivingContainer(container);
        order.Place(createdAt);

        var correlation = Guid.NewGuid();
        var actorGuid = Guid.NewGuid();
        order.RegisterReceipt(
            container.Guid,
            createdAt.AddHours(1),
            actorGuid,
            correlation,
            [new SupplyOrderReceiptLineInput(article.Guid, Scalar.FromAmount(40), [])]);

        await using (var context = postgres.CreateContext())
        {
            context.Articles.Add(article);
            context.Articles.Add(containerArticle);
            context.Items.Add(container);
            context.SupplyOrders.Add(order);

            await context.SaveChangesAsync();
        }

        await using var readContext = postgres.CreateContext();

        var receipts = await new SupplyOrderRepository(readContext).GetReceiptsAsync(order.Guid);

        Assert.NotNull(receipts);
        var receipt = Assert.Single(receipts);
        Assert.Equal(container.Guid, receipt.ReceivingContainerGuid);
        Assert.Equal(correlation, receipt.CorrelationGuid);
        Assert.Equal(actorGuid, receipt.ActorGuid);

        var line = Assert.Single(receipt.Lines);
        Assert.Equal(article.Guid, line.ArticleGuid);
        Assert.Equal(40d, line.Quantity.Value);
        Assert.Empty(line.CreatedItemGuids);
    }

    [Fact]
    public async Task GetReceipts_WhenOrderDoesNotExist_ShouldReturnNull()
    {
        await using var readContext = postgres.CreateContext();

        var receipts = await new SupplyOrderRepository(readContext).GetReceiptsAsync(Guid.NewGuid());

        Assert.Null(receipts);
    }
}
