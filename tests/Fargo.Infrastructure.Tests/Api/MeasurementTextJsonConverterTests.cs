using Fargo.RestApi.JsonConverters;
using System.Text.Json;
using UnitsNet;

namespace Fargo.Infrastructure.Tests.Api;

/// <summary>
/// The wire contract of measurements: text with a number and a unit, such as "2.5 kg", in both directions.
/// </summary>
public class MeasurementTextJsonConverterTests
{
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions().AddFargoJsonConverters();

    private static string Write<T>(T value) => JsonSerializer.Serialize(value, Options);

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
        var mass = JsonSerializer.Deserialize<Mass>($"\"2.5 {sent}\"", Options);

        Assert.Equal(2.5, mass.Value);
        Assert.Equal($"\"2.5 {returned}\"", Write(mass));
    }

    [Theory]
    [InlineData("mm")]
    [InlineData("cm")]
    [InlineData("m")]
    [InlineData("in")]
    [InlineData("ft")]
    public void Length_RoundTrips(string unit)
    {
        var length = JsonSerializer.Deserialize<Length>($"\"10 {unit}\"", Options);

        Assert.Equal($"\"10 {unit}\"", Write(length));
    }

    [Theory]
    [InlineData("mm3", "mm3")]
    [InlineData("CM3", "cm3")]
    [InlineData("M3", "m3")]
    [InlineData("in3", "in3")]
    [InlineData("FT3", "ft3")]
    public void Volume_RoundTripsWithTheCanonicalAbbreviation(string sent, string returned)
    {
        var volume = JsonSerializer.Deserialize<Volume>($"\"2.5 {sent}\"", Options);

        Assert.Equal(2.5, volume.Value);
        Assert.Equal($"\"2.5 {returned}\"", Write(volume));
    }

    [Theory]
    [InlineData("\"2.5 kg\"", 2.5)]
    [InlineData("\"2.5kg\"", 2.5)]
    [InlineData("\"  2.5   KG  \"", 2.5)]
    [InlineData("\"1e3 kg\"", 1000)]
    [InlineData("\"1E3kg\"", 1000)]
    [InlineData("\"-1.5 kg\"", -1.5)]
    [InlineData("\"+4 kg\"", 4)]
    [InlineData("\".5 kg\"", 0.5)]
    [InlineData("\"5. kg\"", 5)]
    public void Mass_AcceptsTheForms(string json, double expected)
        => Assert.Equal(expected, JsonSerializer.Deserialize<Mass>(json, Options).Value);

    [Theory]
    [InlineData(0.00001, "\"1E-05 kg\"")]
    [InlineData(0.0001, "\"0.0001 kg\"")]
    [InlineData(1000, "\"1000 kg\"")]
    [InlineData(2.5, "\"2.5 kg\"")]
    [InlineData(0.000099, "\"9.9E-05 kg\"")]
    [InlineData(1e15, "\"1000000000000000 kg\"")]
    [InlineData(1e16, "\"10000000000000000 kg\"")]
    [InlineData(1e17, "\"1E17 kg\"")]
    [InlineData(1.5e20, "\"1.5E20 kg\"")]
    public void Mass_WritesTheShortestNumber_WithAnExponentOnlyForVerySmallOrLargeValues(double value, string expected)
        => Assert.Equal(expected, Write(Mass.FromKilograms(value)));

    [Theory]
    [InlineData(0.00001)]
    [InlineData(1e17)]
    [InlineData(0.1 + 0.2)]
    [InlineData(123456789.123456789)]
    public void Mass_KeepsEveryDigitThroughAWriteAndARead(double value)
    {
        var back = JsonSerializer.Deserialize<Mass>(Write(Mass.FromKilograms(value)), Options);

        Assert.Equal(value, back.Value);
    }

    [Theory]
    [InlineData("""{"value":1,"unit":"kg"}""")]
    [InlineData("1")]
    [InlineData("true")]
    [InlineData("null")]
    [InlineData("\"\"")]
    [InlineData("\"   \"")]
    [InlineData("\"kg\"")]
    [InlineData("\"2.5\"")]
    [InlineData("\"2,5 kg\"")]
    [InlineData("\"1 000 kg\"")]
    [InlineData("\"1,000 kg\"")]
    [InlineData("\"NaN kg\"")]
    [InlineData("\"Infinity kg\"")]
    [InlineData("\"2.5 kg extra\"")]
    [InlineData("\"kg 2.5\"")]
    [InlineData("\"2.5 stone\"")]
    [InlineData("\"2.5 kilogram\"")]
    [InlineData("\"2.5 Âµg\"")]
    [InlineData("\"2.5 m\"")]
    [InlineData("\"1e999 kg\"")]
    public void Mass_RejectsAnythingButANumberAndADefinedAbbreviation(string json)
        => Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<Mass>(json, Options));

    [Theory]
    [InlineData("\"1 kg\"")]
    [InlineData("\"1 m3\"")]
    [InlineData("""{"value":1,"unit":"m"}""")]
    public void Length_RejectsAnotherUnitOrTheOldObject(string json)
        => Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<Length>(json, Options));

    [Theory]
    [InlineData("\"1 m\"")]
    [InlineData("\"1 cubic meter\"")]
    [InlineData("""{"value":1,"unit":"m3"}""")]
    public void Volume_RejectsAnotherUnitOrTheOldObject(string json)
        => Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<Volume>(json, Options));

    [Fact]
    public void Mass_ErrorListsTheAllowedUnitsAndAnExample()
    {
        var exception = Assert.ThrowsAny<JsonException>(
            () => JsonSerializer.Deserialize<Mass>("\"2.5 stone\"", Options));

        Assert.Contains("mg, g, kg, t, oz, lb", exception.Message);
        Assert.Contains("stone", exception.Message);

        var shape = Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<Mass>("\"heavy\"", Options));

        Assert.Contains("2.5 kg", shape.Message);
    }

    [Fact]
    public void Volume_ErrorListsTheAllowedUnits()
    {
        var exception = Assert.ThrowsAny<JsonException>(
            () => JsonSerializer.Deserialize<Volume>("\"1 acre\"", Options));

        Assert.Contains("mm3, cm3, m3, in3, ft3", exception.Message);
    }

    [Fact]
    public void ADtoWithMeasurements_IsWrittenAndReadAsText()
    {
        var json = Write(new Sample(Mass.FromKilograms(2), Length.FromCentimeters(10), null));

        Assert.Equal("""{"Mass":"2 kg","Length":"10 cm","Volume":null}""", json);

        var back = JsonSerializer.Deserialize<Sample>(json, Options)!;

        Assert.Equal(2, back.Mass!.Value.Value);
        Assert.Equal(10, back.Length!.Value.Value);
        Assert.Null(back.Volume);
    }

    private sealed record Sample(Mass? Mass, Length? Length, Volume? Volume);
}
