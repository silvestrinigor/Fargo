using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Retention;
using Fargo.Application.Dtos.Retention;
using Fargo.Application.Persistence.Repositories;
using Fargo.Maintenance.Options;
using Fargo.Maintenance.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Fargo.Maintenance.Tests;

public class AuditLogRetentionServiceTests
{
    private readonly IRetentionRepository retention = Substitute.For<IRetentionRepository>();

    private readonly ICommandHandler<PurgeExpiredAuditLogsCommand, RetentionResultDto> purge =
        Substitute.For<ICommandHandler<PurgeExpiredAuditLogsCommand, RetentionResultDto>>();

    private readonly AuditLogRetentionOptions settings = new() { BatchSize = 500 };

    private AuditLogRetentionService CreateService()
    {
        var services = new ServiceCollection();

        services.AddSingleton(retention);

        services.AddSingleton(purge);

        return new AuditLogRetentionService(
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            Microsoft.Extensions.Options.Options.Create(settings),
            new FakeTimeProvider(),
            NullLogger<AuditLogRetentionService>.Instance);
    }

    [Fact]
    public async Task WithTheLock_ShouldPurgeWithTheBatchSize()
    {
        retention.TryAcquireJobLockAsync(RetentionJob.AuditLogs, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IAsyncDisposable?>(Substitute.For<IAsyncDisposable>()));

        await CreateService().RunOnceAsync(settings, CancellationToken.None);

        await purge.Received(1).HandleAsync(Arg.Is<PurgeExpiredAuditLogsCommand>(c => c != null && c.BatchSize == 500), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task WithoutTheLock_ShouldDoNothing()
    {
        retention.TryAcquireJobLockAsync(RetentionJob.AuditLogs, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IAsyncDisposable?>(null));

        await CreateService().RunOnceAsync(settings, CancellationToken.None);

        await purge.DidNotReceiveWithAnyArgs().HandleAsync(default!);
    }
}
