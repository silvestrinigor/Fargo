using Fargo.Application.Abstractions;
using Fargo.Application.Dtos.Retention;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Settings;
using Microsoft.Extensions.Logging;

namespace Fargo.Application.Commands.Retention;

/// <summary>
/// Deletes the audit logs older than <see cref="SettingKey.AuditLogRetention"/>, in batches of
/// <paramref name="BatchSize"/>. Does nothing when the setting is off.
/// </summary>
/// <remarks>
/// Not audited itself. Changing the retention is audited, and that audit log is subject to the same retention later.
/// </remarks>
public sealed record PurgeExpiredAuditLogsCommand(int BatchSize) : ICommand<RetentionResultDto>, INonAuditedCommand, ISystemOnlyCommand;

public sealed class PurgeExpiredAuditLogsCommandHandler(
    ISettingRepository settingRepository,
    IRetentionRepository retentionRepository,
    TimeProvider timeProvider,
    ILogger<PurgeExpiredAuditLogsCommandHandler> logger
) : ICommandHandler<PurgeExpiredAuditLogsCommand, RetentionResultDto>
{
    public async Task<RetentionResultDto> HandleAsync(
        PurgeExpiredAuditLogsCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(command.BatchSize);

        var settings = await settingRepository.GetAllAsync(cancellationToken);

        if (Setting.EffectiveAuditLogRetention(settings) is not { } retention)
        {
            return new RetentionResultDto(0, null);
        }

        var cutoff = timeProvider.GetUtcNow() - retention;

        long total = 0;

        while (true)
        {
            var deleted = await retentionRepository.DeleteAuditLogsBeforeAsync(cutoff, command.BatchSize, cancellationToken);

            total += deleted;

            if (deleted < command.BatchSize)
            {
                break;
            }
        }

        if (total > 0)
        {
            logger.AuditLogsPurged(total, cutoff);
        }

        return new RetentionResultDto(total, cutoff);
    }
}
