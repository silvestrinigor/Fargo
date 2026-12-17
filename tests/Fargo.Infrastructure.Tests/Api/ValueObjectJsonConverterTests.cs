using Fargo.Application.Common.Paging;
using Fargo.Core.Informations;
using Fargo.RestApi.JsonConverters;
using System.Drawing;
using System.Text.Json;
using UnitsNet;

namespace Fargo.Infrastructure.Tests.Api;

public class ValueObjectJsonConverterTests
{
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions().AddFargoJsonConverters();

    [Fact]
    public void Name_RoundTrips()
    {
        var name = JsonSerializer.Deserialize<Name>("\"Box\"", Options);

        Assert.Equal("\"Box\"", JsonSerializer.Serialize(name, Options));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("1")]
    [InlineData("\"\"")]
    public void Name_RejectsNonStringsAndInvalidValues(string json)
        => Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<Name>(json, Options));

    [Theory]
    [InlineData("0")]
    [InlineData("1001")]
    [InlineData("1.5")]
    [InlineData("99999999999")]
    [InlineData("\"5\"")]
    [InlineData("null")]
    public void Limit_RejectsOutOfRangeFractionalAndNonNumbers(string json)
        => Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<Limit>(json, Options));

    [Fact]
    public void Limit_RoundTrips()
        => Assert.Equal(10, JsonSerializer.Deserialize<Limit>("10", Options).Value);

    [Theory]
    [InlineData("\"not-a-color\"")]
    [InlineData("\"red\"")]
    [InlineData("\"#FFF\"")]
    [InlineData("\"#FFFFFFFF\"")]
    [InlineData("\"#GGGGGG\"")]
    [InlineData("\"#-12345\"")]
    [InlineData("null")]
    [InlineData("\"\"")]
    [InlineData("5")]
    public void Color_RejectsInvalidInputWithJsonException(string json)
        => Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<Color>(json, Options));

    [Theory]
    [InlineData("#1A2B3C", "#1A2B3C")]
    [InlineData("#ffffff", "#FFFFFF")]
    [InlineData("#000000", "#000000")]
    public void Color_RoundTripsAsUpperCaseHex(string sent, string returned)
    {
        var color = JsonSerializer.Deserialize<Color>($"\"{sent}\"", Options);

        Assert.Equal(255, color.A);
        Assert.Equal($"\"{returned}\"", JsonSerializer.Serialize(color, Options));
    }

    [Fact]
    public void Density_RoundTripsAndRejectsBadInput()
    {
        var unit = Density.GetAbbreviation(UnitsNet.Units.DensityUnit.KilogramPerCubicMeter);
        var density = JsonSerializer.Deserialize<Density>($$"""{"value":1.5,"unit":"{{unit}}"}""", Options);

        Assert.Equal(1.5, density.Value);

        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<Density>($$"""{"unit":"{{unit}}"}""", Options));
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<Density>($$"""{"value":"1","unit":"{{unit}}"}""", Options));
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<Density>("""{"value":1,"unit":"nope"}""", Options));
    }

    [Fact]
    public void Measurement_RejectsRepeatedProperties()
        => Assert.ThrowsAny<JsonException>(() =>
            JsonSerializer.Deserialize<Mass>("""{"value":1,"value":2,"unit":"kg"}""", Options));
}
