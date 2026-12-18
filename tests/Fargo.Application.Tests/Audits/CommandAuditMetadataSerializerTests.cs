using Fargo.Application.Auditing;
using Fargo.Core.Audits;
using UnitsNet;

namespace Fargo.Application.Tests.Audits;

public class CommandAuditMetadataSerializerTests
{
    private sealed record Sample(Mass? Mass, Length? Length, Volume? Volume);

    private static AuditValue.Object Member(AuditMetadata metadata, string name)
        => Assert.IsType<AuditValue.Object>(metadata.Values[name]);

    [Fact]
    public void Serialize_Mass_IsWrittenAsValueAndUnit()
    {
        var metadata = CommandAuditMetadataSerializer.Serialize(new Sample(Mass.FromKilograms(2), null, null));

        var mass = Member(metadata, "mass");

        Assert.Equal(["unit", "value"], mass.Value.Keys.Order());
        Assert.Equal(new AuditValue.Number(2m), mass.Value["value"]);
        Assert.Equal(new AuditValue.String("kg"), mass.Value["unit"]);
    }

    [Fact]
    public void Serialize_LengthAndVolume_AreWrittenAsValueAndUnit()
    {
        var metadata = CommandAuditMetadataSerializer.Serialize(
            new Sample(null, Length.FromCentimeters(10), Volume.FromCubicMeters(1.5)));

        Assert.Equal(new AuditValue.String("cm"), Member(metadata, "length").Value["unit"]);
        Assert.Equal(new AuditValue.String("m3"), Member(metadata, "volume").Value["unit"]);
        Assert.IsType<AuditValue.Null>(metadata.Values["mass"]);
    }
}
