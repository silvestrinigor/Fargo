using Fargo.Api.JsonConverters;
using System.Text.Json;
using UnitsNet;

namespace Fargo.Infrastructure.Tests.Api;

/// <summary>
/// The wire contract of measurements: unit abbreviations as strings in both directions, never numbers.
/// </summary>
public class MeasurementJsonConverterTests
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new MassJsonConverter(), new LengthJsonConverter(), new AreaJsonConverter() },
    };

    [Theory]
    [InlineData("mg", "mg")]
    [InlineData("g", "g")]
    [InlineData("KG", "kg")]
    [InlineData("Kg", "kg")]
    [InlineData("t", "t")]
    [InlineData("oz", "oz")]
    [InlineData("LB", "lb")]
    public void Mass_RoundTripsWithTheCanonicalAbbreviation(string sent, string returned)
    {
        var mass = JsonSerializer.Deserialize<Mass>($$"""{"value":2.5,"unit":"{{sent}}"}""", Options);

        Assert.Equal(2.5, mass.Value);
        Assert.Equal($$"""{"value":2.5,"unit":"{{returned}}"}""", JsonSerializer.Serialize(mass, Options));
    }

    [Theory]
    [InlineData("mm")]
    [InlineData("cm")]
    [InlineData("m")]
    [InlineData("in")]
    [InlineData("ft")]
    public void Length_RoundTrips(string unit)
    {
        var length = JsonSerializer.Deserialize<Length>($$"""{"value":10,"unit":"{{unit}}"}""", Options);

        Assert.Equal($$"""{"value":10,"unit":"{{unit}}"}""", JsonSerializer.Serialize(length, Options));
    }

    [Theory]
    [InlineData("""{"value":1,"unit":3}""")]
    [InlineData("""{"value":1,"unit":"µg"}""")]
    [InlineData("""{"value":1,"unit":"st"}""")]
    [InlineData("""{"value":1,"unit":"kilogram"}""")]
    [InlineData("""{"value":1}""")]
    [InlineData("""{"unit":"kg"}""")]
    [InlineData("""{"value":"1","unit":"kg"}""")]
    [InlineData("1")]
    public void Mass_RejectsAnythingButANumberAndADefinedAbbreviation(string json)
        => Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Mass>(json, Options));

    [Theory]
    [InlineData("mm2", "mm2")]
    [InlineData("CM2", "cm2")]
    [InlineData("M2", "m2")]
    [InlineData("in2", "in2")]
    [InlineData("FT2", "ft2")]
    public void Area_RoundTripsWithTheCanonicalAbbreviation(string sent, string returned)
    {
        var area = JsonSerializer.Deserialize<Area>($$"""{"value":2.5,"unit":"{{sent}}"}""", Options);

        Assert.Equal(2.5, area.Value);
        Assert.Equal($$"""{"value":2.5,"unit":"{{returned}}"}""", JsonSerializer.Serialize(area, Options));
    }

    [Theory]
    [InlineData("""{"value":1,"unit":2}""")]
    [InlineData("""{"value":1,"unit":"m"}""")]
    [InlineData("""{"value":1,"unit":"kg"}""")]
    [InlineData("""{"value":1,"unit":"square meter"}""")]
    [InlineData("""{"value":1}""")]
    [InlineData("""{"unit":"m2"}""")]
    [InlineData("1")]
    public void Area_RejectsAnythingButANumberAndADefinedAbbreviation(string json)
        => Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Area>(json, Options));

    [Fact]
    public void Area_ErrorListsTheAllowedUnits()
    {
        var exception = Assert.Throws<JsonException>(
            () => JsonSerializer.Deserialize<Area>("""{"value":1,"unit":"acre"}""", Options));

        Assert.Contains("mm2, cm2, m2, in2, ft2", exception.Message);
    }

    [Fact]
    public void Length_RejectsAMassUnit()
        => Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Length>("""{"value":1,"unit":"kg"}""", Options));

    [Fact]
    public void Mass_ErrorListsTheAllowedUnits()
    {
        var exception = Assert.Throws<JsonException>(
            () => JsonSerializer.Deserialize<Mass>("""{"value":1,"unit":"stone"}""", Options));

        Assert.Contains("mg, g, kg, t, oz, lb", exception.Message);
    }
}