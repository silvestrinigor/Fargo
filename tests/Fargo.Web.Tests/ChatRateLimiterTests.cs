using Fargo.Web.Chat;
using Microsoft.Extensions.Options;

namespace Fargo.Web.Tests;

public class ChatRateLimiterTests
{
    private static ChatRateLimiter Limiter(int perMinute, int perDay)
        => new(Options.Create(new ChatFeatureOptions { MaxMessagesPerMinute = perMinute, MaxMessagesPerDay = perDay }));

    [Fact]
    public void AllowsUpToTheMinuteLimit_ThenBlocks()
    {
        var limiter = Limiter(perMinute: 3, perDay: 1000);
        var user = Guid.NewGuid();

        Assert.True(limiter.TryAcquire(user));
        Assert.True(limiter.TryAcquire(user));
        Assert.True(limiter.TryAcquire(user));
        Assert.False(limiter.TryAcquire(user));
    }

    [Fact]
    public void EnforcesTheDailyQuota()
    {
        var limiter = Limiter(perMinute: 100, perDay: 2);
        var user = Guid.NewGuid();

        Assert.True(limiter.TryAcquire(user));
        Assert.True(limiter.TryAcquire(user));
        Assert.False(limiter.TryAcquire(user));
    }

    [Fact]
    public void LimitsAreIndependentPerUser()
    {
        var limiter = Limiter(perMinute: 1, perDay: 1000);
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();

        Assert.True(limiter.TryAcquire(a));
        Assert.False(limiter.TryAcquire(a));
        Assert.True(limiter.TryAcquire(b));
    }
}
