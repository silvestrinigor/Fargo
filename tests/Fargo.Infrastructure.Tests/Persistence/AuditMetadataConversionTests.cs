using Fargo.Core.Audits;
using Fargo.Infrastructure.Persistence.ValueComparers;
using Fargo.Infrastructure.Persistence.ValueConverters;
using System.Text.Json;

namespace Fargo.Infrastructure.Tests.Persistence;

public class AuditMetadataConversionTests
{
    private static readonly AuditMetadataValueConverter Converter = new();

    private static AuditMetadata Sample()
    {
        var metadata = new AuditMetadata();

        metadata.Add("name", new AuditValue.String("Box"));
        metadata.Add("count", new AuditValue.Number(1.50m));
        metadata.Add("active", new AuditValue.Boolean(true));
        metadata.Add("nothing", new AuditValue.Null());
        metadata.Add("tags", new AuditValue.Array([new AuditValue.String("a"), new AuditValue.Number(2)]));
        metadata.Add("nested", new AuditValue.Object(new Dictionary<string, AuditValue>
        {
            ["inner"] = new AuditValue.Boolean(false),
        }));

        return metadata;
    }

    private static string ToJson(AuditMetadata metadata)
        => (string)Converter.ConvertToProvider(metadata)!;

    [Fact]
    public void RoundTrips_EveryAuditValueKind()
    {
        var json = ToJson(Sample());

        var restored = (AuditMetadata)Converter.ConvertFromProvider(json)!;

        Assert.Equal(json, ToJson(restored));
        Assert.Equal(new AuditValue.Number(1.50m), restored.Values["count"]);
        Assert.IsType<AuditValue.Null>(restored.Values["nothing"]);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("\"x\"")]
    public void Deserialize_RejectsAnythingButAnObject(string json)
        => Assert.Throws<JsonException>(() => Converter.ConvertFromProvider(json));

    [Theory]
    [InlineData("""{"a":1,"a":2}""")]
    [InlineData("""{"x":{"a":1,"a":2}}""")]
    public void Deserialize_RejectsDuplicateKeys(string json)
        => Assert.Throws<JsonException>(() => Converter.ConvertFromProvider(json));

    [Fact]
    public void Comparer_DetectsAnInPlaceChange()
    {
        var comparer = new AuditMetadataValueComparer();
        var original = Sample();
        var snapshot = comparer.Snapshot(original);

        Assert.True(comparer.Equals(original, snapshot));
        Assert.NotSame(original, snapshot);

        original.Add("extra", new AuditValue.String("x"));

        Assert.False(comparer.Equals(original, snapshot));
    }

    [Fact]
    public void Comparer_GivesEqualMetadataTheSameHashCode()
    {
        var comparer = new AuditMetadataValueComparer();

        Assert.Equal(comparer.GetHashCode(Sample()), comparer.GetHashCode(Sample()));
    }
}
