using Microsoft.Extensions.Logging;

namespace Fargo.Application.Commands.Retention;

internal static partial class RetentionLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Event retention deleted {Deleted} {EventType} events before {Cutoff}.")]
    internal static partial void EventsPurged(this ILogger logger, long deleted, Core.Events.EventType eventType, DateTimeOffset cutoff);

    [LoggerMessage(Level = LogLevel.Information, Message = "Event retention compacted {Compacted} stock events of article {ArticleGuid} before {Cutoff} into {Balances} opening balances.")]
    internal static partial void StockCompacted(this ILogger logger, long compacted, Guid articleGuid, DateTimeOffset cutoff, int balances);

    [LoggerMessage(Level = LogLevel.Information, Message = "Audit log retention deleted {Deleted} audit logs before {Cutoff}.")]
    internal static partial void AuditLogsPurged(this ILogger logger, long deleted, DateTimeOffset cutoff);
}
