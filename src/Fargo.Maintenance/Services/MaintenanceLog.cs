namespace Fargo.Maintenance.Services;

internal static partial class MaintenanceLog
{
    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Purging expired idempotency keys failed; trying again at the next interval.")]
    public static partial void IdempotencyKeyPurgeFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Purging published outbox messages failed; trying again at the next interval.")]
    public static partial void OutboxPurgeFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Purging finished inbox messages failed; trying again at the next interval.")]
    public static partial void InboxPurgeFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Event retention failed; trying again at the next interval.")]
    public static partial void EventRetentionFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Compacting the stock events of article {ArticleGuid} failed; trying again at the next interval.")]
    public static partial void StockCompactionFailed(this ILogger logger, Exception exception, Guid articleGuid);

    [LoggerMessage(
        Level = LogLevel.Debug,
        Message = "Event retention skipped: another instance is running it.")]
    public static partial void EventRetentionSkipped(this ILogger logger);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Audit log retention failed; trying again at the next interval.")]
    public static partial void AuditLogRetentionFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Debug,
        Message = "Audit log retention skipped: another instance is running it.")]
    public static partial void AuditLogRetentionSkipped(this ILogger logger);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Recalculating the container figures failed; trying again at the next interval.")]
    public static partial void ContainerMetricsFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Reconciling the container figures failed; trying again at the next interval.")]
    public static partial void ContainerMetricsReconciliationFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Reconciled the figures of {Count} containers.")]
    public static partial void ContainerMetricsReconciled(this ILogger logger, int count);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Recording the expired items failed; trying again at the next interval.")]
    public static partial void ShelfLifeFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Recorded the expiry of {Count} items.")]
    public static partial void ItemsExpired(this ILogger logger, int count);
}
