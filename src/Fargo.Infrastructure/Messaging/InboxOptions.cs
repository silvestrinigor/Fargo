using System.ComponentModel.DataAnnotations;

namespace Fargo.Infrastructure.Messaging;

/// <summary>
/// The broker connection itself is configured by the Aspire RabbitMQ client integration.
/// </summary>
public sealed class InboxOptions
{
    public const string SectionName = "Inbox";

    /// <summary>
    /// The durable queue the worker consumes. Producers publish to <see cref="Exchange"/>, a fanout exchange bound to it.
    /// </summary>
    [Required]
    [MinLength(1)]
    public string Queue { get; set; } = "fargo.inbox";

    /// <summary>
    /// Producers need publish permission on this exchange only.
    /// </summary>
    [Required]
    [MinLength(1)]
    public string Exchange { get; set; } = "fargo.inbox";

    /// <summary>
    /// Messages that were rejected or ran out of attempts are parked in <see cref="DeadLetterQueue"/>.
    /// </summary>
    public string DeadLetterQueue => Queue + ".dlq";

    public string DeadLetterExchange => Queue + ".dlx";

    /// <summary>
    /// Unacknowledged messages the broker delivers ahead. The worker still applies them one at a time, in order.
    /// </summary>
    [Range(1, 1000)]
    public ushort PrefetchCount { get; set; } = 10;

    /// <summary>
    /// How many times a message is tried when it fails for a transient reason (for example the database being down)
    /// before it goes to the dead-letter queue.
    /// </summary>
    [Range(1, 100)]
    public int MaxAttempts { get; set; } = 5;

    /// <summary>
    /// The wait before the second attempt; it doubles for each further one, up to <see cref="MaxRetryDelay"/>.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:00.010", "00:10:00")]
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(2);

    [Range(typeof(TimeSpan), "00:00:00.010", "01:00:00")]
    public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromMinutes(1);
}
