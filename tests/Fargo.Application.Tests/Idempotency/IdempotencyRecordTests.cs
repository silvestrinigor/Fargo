using Fargo.Application.Idempotency;

namespace Fargo.Application.Tests.Idempotency;

public class IdempotencyRecordTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static IdempotencyRecord Record(string? requestHash)
        => IdempotencyRecord.Create(Guid.NewGuid(), Guid.NewGuid(), "ItemCreateCommand", requestHash, response: null, Now, TimeSpan.FromHours(24));

    [Fact]
    public void IsForRequest_WithTheSameHash_ShouldMatch()
        => Assert.True(Record("ABC").IsForRequest("ABC"));

    [Fact]
    public void IsForRequest_WithADifferentHash_ShouldNotMatch()
        => Assert.False(Record("ABC").IsForRequest("DEF"));

    [Fact]
    public void IsForRequest_WhenTheRecordHasNoHash_ShouldMatchAnyRequest()
    {
        // A record written before the column existed keeps working: it matches whatever request retries it.
        var record = Record(requestHash: null);

        Assert.True(record.IsForRequest("ABC"));
        Assert.True(record.IsForRequest(null));
    }

    [Fact]
    public void Renew_ShouldReplaceTheRequestHash()
    {
        var record = Record("ABC");

        record.Renew("ItemCreateCommand", "DEF", response: null, Now, TimeSpan.FromHours(24));

        Assert.Equal("DEF", record.RequestHash);
        Assert.True(record.IsForRequest("DEF"));
    }
}
