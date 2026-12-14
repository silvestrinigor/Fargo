using Fargo.Application.Common.Paging;
using Fargo.Core.Identity.Credentials;
using Fargo.Core.Identity.Tokens;
using Fargo.Core.Informations;
using Fargo.Core.Units;
using System.Text.Json;
using System.Text.Json.Serialization;
using UnitsNet;
using UnitsNet.Units;

namespace Fargo.RestApi.JsonConverters;

public static class JsonSerializerOptionsExtensions
{
    /// <remarks>
    /// A new value object that travels in a request body needs one line here; without it the type falls back to the
    /// default serializer and skips its validation.
    /// </remarks>
    public static JsonSerializerOptions AddFargoJsonConverters(this JsonSerializerOptions options)
    {
        options.Converters.Add(new StringValueJsonConverter<Name>(s => new Name(s), v => v.Value));
        options.Converters.Add(new StringValueJsonConverter<FirstName>(s => new FirstName(s), v => v.Value));
        options.Converters.Add(new StringValueJsonConverter<LastName>(s => new LastName(s), v => v.Value));
        options.Converters.Add(new StringValueJsonConverter<Description>(s => new Description(s), v => v.Value));
        options.Converters.Add(new StringValueJsonConverter<Nameid>(s => new Nameid(s), v => v.Value));
        options.Converters.Add(new StringValueJsonConverter<ExternalId>(s => new ExternalId(s), v => v.Value));
        options.Converters.Add(new StringValueJsonConverter<Password>(s => new Password(s), v => v.Value));
        options.Converters.Add(new StringValueJsonConverter<Token>(s => new Token(s), v => v.Value));

        options.Converters.Add(new Int32ValueJsonConverter<Limit>(i => new Limit(i), v => v.Value));
        options.Converters.Add(new Int32ValueJsonConverter<Page>(i => new Page(i), v => v.Value));
        options.Converters.Add(new Int32ValueJsonConverter<UnitValueScore>(i => new UnitValueScore(i), v => v.Value));

        options.Converters.Add(new MeasurementTextJsonConverter<Mass, MassUnit>(
            "Mass",
            "2.5 kg",
            MeasurementUnits.MassAbbreviations,
            s => MeasurementUnits.TryParseMass(s, out var u) ? u.UnitsNetUnit : null,
            (v, u) => Mass.From(v, u),
            q => q.Value,
            q => q.Unit,
            u => MeasurementUnits.Of(u).Abbreviation));

        options.Converters.Add(new MeasurementTextJsonConverter<Length, LengthUnit>(
            "Length",
            "10 cm",
            MeasurementUnits.LengthAbbreviations,
            s => MeasurementUnits.TryParseLength(s, out var u) ? u.UnitsNetUnit : null,
            (v, u) => Length.From(v, u),
            q => q.Value,
            q => q.Unit,
            u => MeasurementUnits.Of(u).Abbreviation));

        options.Converters.Add(new MeasurementTextJsonConverter<Volume, VolumeUnit>(
            "Volume",
            "1.5 m3",
            MeasurementUnits.VolumeAbbreviations,
            s => MeasurementUnits.TryParseVolume(s, out var u) ? u.UnitsNetUnit : null,
            (v, u) => Volume.From(v, u),
            q => q.Value,
            q => q.Unit,
            u => MeasurementUnits.Of(u).Abbreviation));

        options.Converters.Add(new MeasurementJsonConverter<Density, DensityUnit>(
            "Density",
            "any UnitsNet density abbreviation",
            ParseDensityUnit,
            (v, u) => Density.From(v, u),
            q => q.Value,
            q => q.Unit,
            Density.GetAbbreviation));

        // Enums go out by name, so a paged result shows the sort direction as text rather than a number.
        options.Converters.Add(new JsonStringEnumConverter<SortDirection>());

        options.Converters.Add(new ColorJsonConverter());
        options.Converters.Add(new ScalarJsonConverter());
        options.Converters.Add(new AuditValueJsonConverter());

        return options;
    }

    private static DensityUnit? ParseDensityUnit(string abbreviation)
        => UnitParser.Default.TryParse<DensityUnit>(abbreviation, out var unit) ? unit : null;
}
