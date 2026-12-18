using Microsoft.Extensions.Options;
using System.Collections.Concurrent;

namespace Fargo.Web.Chat;

/// <summary>
/// Limits how many messages a user may send: a rolling-minute rate and a daily quota. In-process (per instance),
/// which is enough for a single web instance; move the counters to Redis to share them across instances.
/// </summary>
public sealed class ChatRateLimiter(IOptions<ChatFeatureOptions> options, TimeProvider? timeProvider = null)
{
    private readonly ChatFeatureOptions _options = options.Value;
    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private readonly ConcurrentDictionary<Guid, Counter> _counters = new();

    /// <summary>Records a message for the user and returns whether it is within the limits.</summary>
    public bool TryAcquire(Guid userId)
    {
        var now = _time.GetUtcNow();
        var counter = _counters.GetOrAdd(userId, _ => new Counter());

        lock (counter)
        {
            while (counter.Minute.Count > 0 && now - counter.Minute.Peek() >= TimeSpan.FromMinutes(1))
            {
                counter.Minute.Dequeue();
            }

            if (counter.DayStart.UtcDateTime.Date != now.UtcDateTime.Date)
            {
                counter.DayStart = now;
                counter.DayCount = 0;
            }

            if (counter.Minute.Count >= _options.MaxMessagesPerMinute || counter.DayCount >= _options.MaxMessagesPerDay)
            {
                return false;
            }

            counter.Minute.Enqueue(now);
            counter.DayCount++;

            return true;
        }
    }

    private sealed class Counter
    {
        public Queue<DateTimeOffset> Minute { get; } = new();

        public DateTimeOffset DayStart { get; set; }

        public int DayCount { get; set; }
    }
}
