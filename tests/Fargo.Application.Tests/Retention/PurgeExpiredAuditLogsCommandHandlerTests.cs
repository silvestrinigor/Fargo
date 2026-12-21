using Fargo.Application.Commands.Retention;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Settings;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Fargo.Application.Tests.Retention;

public class PurgeExpiredAuditLogsCommandHandlerTests
{
    private readonly ISettingRepository settingRepository = Substitute.For<ISettingRepository>();
    private readonly IRetentionRepository retentionRepository = Substitute.For<IRetentionRepository>();
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero));

    private PurgeExpiredAuditLogsCommandHandler CreateHandler()
        => new(settingRepository, retentionRepository, clock, NullLogger<PurgeExpiredAuditLogsCommandHandler>.Instance);

    private void Settings(params Setting[] settings)
        => settingRepository.GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Setting>>(settings));

    [Fact]
    public async Task WithoutRetention_ShouldDeleteNothing()
    {
        // A stock-event retention does not apply to audit logs.
        Settings(Setting.New(SettingKey.StockEventRetention, null, TimeSpan.FromDays(30), clock.GetUtcNow(), Guid.Empty));

        var result = await CreateHandler().HandleAsync(new PurgeExpiredAuditLogsCommand(100));

        Assert.Equal(0, result.DeletedCount);
        Assert.Null(result.Cutoff);
        await retentionRepository.DidNotReceiveWithAnyArgs().DeleteAuditLogsBeforeAsync(default, default);
    }

    [Fact]
    public async Task ShouldDeleteOlderLogsInBatchesUntilAShortOne()
    {
        Settings(Setting.New(SettingKey.AuditLogRetention, null, TimeSpan.FromDays(365), clock.GetUtcNow(), Guid.Empty));
        var cutoff = clock.GetUtcNow().AddDays(-365);
        retentionRepository.DeleteAuditLogsBeforeAsync(cutoff, 50, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(50), Task.FromResult(0));

        var result = await CreateHandler().HandleAsync(new PurgeExpiredAuditLogsCommand(50));

        Assert.Equal(50, result.DeletedCount);
        Assert.Equal(cutoff, result.Cutoff);
        await retentionRepository.Received(2).DeleteAuditLogsBeforeAsync(cutoff, 50, Arg.Any<CancellationToken>());
    }
}
