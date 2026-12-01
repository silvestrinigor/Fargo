using Fargo.Application.Common.Exceptions;
using Fargo.Application.Common.Paging;
using Fargo.Application.Queries.Audits;
using Fargo.Core.Audits;
using Fargo.Core.Entities.Actors;
using Fargo.Infrastructure.Persistence;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Tests.Repositories;

public class AuditLogRepositoryTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly AuditLogAccessScope GlobalScope = new(Guid.NewGuid(), [], HasGlobalAccess: true);

    private static readonly Pagination FirstPage = new(new Page(1), new Limit(10));

    private static AuditLog Log(Guid actorGuid, AuditLogType type, int minutesAfterStart)
        => AuditLog.ForCommand(
            actorGuid,
            ActorType.User,
            type,
            "TestCommand",
            new AuditMetadata(),
            Start.AddMinutes(minutesAfterStart));

    private static async Task<(FargoDbContext Context, AuditLogRepository Repository)> SeedAsync(
        params AuditLog[] logs)
    {
        var context = TestDbContextFactory.Create();
        var repository = new AuditLogRepository(context);

        foreach (var log in logs)
        {
            repository.Add(log);
        }

        await context.SaveChangesAsync();

        return (context, repository);
    }

    [Fact]
    public async Task GetManyInfoAsync_WhenNoSort_ReturnsNewestFirst()
    {
        var actor = Guid.NewGuid();
        var (context, repository) = await SeedAsync(
            Log(actor, AuditLogType.EntityCreated, 1),
            Log(actor, AuditLogType.EntityCreated, 3),
            Log(actor, AuditLogType.EntityCreated, 2));
        await using var _ = context;

        var page = await repository.GetManyInfoAsync(FirstPage, GlobalScope);

        Assert.Equal(
            [Start.AddMinutes(3), Start.AddMinutes(2), Start.AddMinutes(1)],
            page.Items.Select(a => a.OccurredAt));
    }

    [Fact]
    public async Task GetManyInfoAsync_WhenSortAscending_ReturnsOldestFirst()
    {
        var actor = Guid.NewGuid();
        var (context, repository) = await SeedAsync(
            Log(actor, AuditLogType.EntityCreated, 2),
            Log(actor, AuditLogType.EntityCreated, 1));
        await using var _ = context;

        var page = await repository.GetManyInfoAsync(
            FirstPage, GlobalScope, sort: new Sort("occurredat", SortDirection.Ascending));

        Assert.Equal(
            [Start.AddMinutes(1), Start.AddMinutes(2)],
            page.Items.Select(a => a.OccurredAt));
    }

    [Fact]
    public async Task GetManyInfoAsync_WhenSortByAuditLogTypeDescending_OrdersByType()
    {
        var actor = Guid.NewGuid();
        var (context, repository) = await SeedAsync(
            Log(actor, AuditLogType.EntityCreated, 1),
            Log(actor, AuditLogType.EntityDeleted, 2));
        await using var _ = context;

        var page = await repository.GetManyInfoAsync(
            FirstPage, GlobalScope, sort: new Sort("auditlogtype", SortDirection.Descending));

        Assert.Equal(
            [AuditLogType.EntityDeleted, AuditLogType.EntityCreated],
            page.Items.Select(a => a.AuditLogType));
    }

    [Fact]
    public async Task GetManyInfoAsync_WhenSortFieldUnknown_Throws()
    {
        var (context, repository) = await SeedAsync(Log(Guid.NewGuid(), AuditLogType.EntityCreated, 1));
        await using var _ = context;

        await Assert.ThrowsAsync<InvalidSortFieldFargoApplicationException>(
            () => repository.GetManyInfoAsync(
                FirstPage, GlobalScope, sort: new Sort("commandname", SortDirection.Ascending)));
    }

    [Fact]
    public async Task Model_DeletesAuditLogsWithTheirActor()
    {
        await using var context = TestDbContextFactory.Create();

        var foreignKey = context.Model.FindEntityType(typeof(AuditLog))!
            .GetForeignKeys()
            .Single(fk => fk.PrincipalEntityType.ClrType == typeof(Actor));

        Assert.Equal(DeleteBehavior.Cascade, foreignKey.DeleteBehavior);
        Assert.Equal(nameof(AuditLog.ActorGuid), foreignKey.Properties.Single().Name);
    }

    [Fact]
    public async Task GetManyInfoAsync_ReportsTheAppliedSort()
    {
        var (context, repository) = await SeedAsync(Log(Guid.NewGuid(), AuditLogType.EntityCreated, 1));
        await using var _ = context;

        var defaulted = await repository.GetManyInfoAsync(FirstPage, GlobalScope);
        var requested = await repository.GetManyInfoAsync(
            FirstPage, GlobalScope, sort: new Sort("actorguid", SortDirection.Ascending));

        Assert.Equal(new Sort("occurredat", SortDirection.Descending), defaulted.Sort);
        Assert.Equal(new Sort("actorguid", SortDirection.Ascending), requested.Sort);
    }
}