using Fargo.Application.Common.Exceptions;
using Fargo.Application.Common.Paging;
using Fargo.Application.Queries.Audits;
using Fargo.Core.Audits;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Identity.Credentials;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;
using System.Net;

namespace Fargo.Infrastructure.Tests.Repositories;

public class AuditLogRepositoryTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly AuditLogAccessScope GlobalScope = new(Guid.NewGuid(), [], HasGlobalAccess: true);

    private static readonly Pagination FirstPage = new(new Page(1), new Limit(10));

    private static AuditLog Log(Guid actorGuid, AuditLogType type, int minutesAfterStart)
        => AuditLog.ForCommand(actorGuid, type, new AuditMetadata(), Start.AddMinutes(minutesAfterStart));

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
            Log(actor, AuditLogType.ArticleCreate, 1),
            Log(actor, AuditLogType.ArticleCreate, 3),
            Log(actor, AuditLogType.ArticleCreate, 2));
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
            Log(actor, AuditLogType.ArticleCreate, 2),
            Log(actor, AuditLogType.ArticleCreate, 1));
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
            Log(actor, AuditLogType.ArticleCreate, 1),
            Log(actor, AuditLogType.ArticleDelete, 2));
        await using var _ = context;

        var page = await repository.GetManyInfoAsync(
            FirstPage, GlobalScope, sort: new Sort("auditlogtype", SortDirection.Descending));

        Assert.Equal(
            [AuditLogType.ArticleDelete, AuditLogType.ArticleCreate],
            page.Items.Select(a => a.AuditLogType));
    }

    [Fact]
    public async Task GetManyInfoAsync_WhenSortFieldUnknown_Throws()
    {
        var (context, repository) = await SeedAsync(Log(Guid.NewGuid(), AuditLogType.ArticleCreate, 1));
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
        var (context, repository) = await SeedAsync(Log(Guid.NewGuid(), AuditLogType.ArticleCreate, 1));
        await using var _ = context;

        var defaulted = await repository.GetManyInfoAsync(FirstPage, GlobalScope);
        var requested = await repository.GetManyInfoAsync(
            FirstPage, GlobalScope, sort: new Sort("actorguid", SortDirection.Ascending));

        Assert.Equal(new Sort("occurredat", SortDirection.Descending), defaulted.Sort);
        Assert.Equal(new Sort("actorguid", SortDirection.Ascending), requested.Sort);
    }

    [Fact]
    public async Task GetManyInfoAsync_WhenFilteringByActorType_UsesTheTypeOfTheActor()
    {
        var user = Actor.NewUser(new Nameid("alice"));
        var service = Actor.NewServiceAccount(new Nameid("svc"), new PasswordHash("hash"));

        var (context, repository) = await SeedAsync(
            Log(user.Guid, AuditLogType.ArticleCreate, 1),
            Log(service.Guid, AuditLogType.ArticleCreate, 2));
        await using var _ = context;
        context.Actors.AddRange(user, service);

        await context.SaveChangesAsync();

        var page = await repository.GetManyInfoAsync(FirstPage, GlobalScope, actorType: ActorType.Service);

        Assert.Equal([service.Guid], page.Items.Select(a => a.ActorGuid));
    }

    [Fact]
    public async Task GetManyInfoAsync_WhenFilteringByAuditLogTypeAndSource_ReturnsOnlyMatches()
    {
        var actor = Guid.NewGuid();
        var (context, repository) = await SeedAsync(
            Log(actor, AuditLogType.ArticleCreate, 1),
            Log(actor, AuditLogType.ArticleDelete, 2),
            AuditLog.ForCommand(
                actor, AuditLogType.ArticleDelete, new AuditMetadata(), Start.AddMinutes(3), AuditSourceType.Integration));
        await using var _ = context;

        var byType = await repository.GetManyInfoAsync(
            FirstPage, GlobalScope, auditLogType: AuditLogType.ArticleDelete);
        var bySource = await repository.GetManyInfoAsync(
            FirstPage, GlobalScope, sourceType: AuditSourceType.Integration);

        Assert.Equal(2, byType.TotalCount);
        Assert.Equal(AuditSourceType.Integration, Assert.Single(bySource.Items).SourceType);
    }

    [Fact]
    public async Task GetManyInfoAsync_ReturnsTheSourceIpAndLlmFlag()
    {
        var (context, repository) = await SeedAsync(AuditLog.ForCommand(
            Guid.NewGuid(),
            AuditLogType.ArticleCreate,
            new AuditMetadata(),
            Start,
            AuditSourceType.Http,
            IPAddress.Parse("10.1.2.3"),
            isLlmRequest: true));
        await using var _ = context;

        var item = Assert.Single((await repository.GetManyInfoAsync(FirstPage, GlobalScope)).Items);

        Assert.Equal("10.1.2.3", item.IpAddress);
        Assert.True(item.IsLlmRequest);
    }
}
