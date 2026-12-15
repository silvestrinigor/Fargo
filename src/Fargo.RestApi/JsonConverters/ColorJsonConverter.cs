using Fargo.Core.Common;
using System.Drawing;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fargo.RestApi.JsonConverters;

/// <summary>
/// A color is the string <c>#RRGGBB</c>, matching the pattern published in the OpenAPI document. Color names, short
/// forms and alpha are not accepted, and the output is always upper-case hex.
/// </summary>
public sealed class ColorJsonConverter : JsonConverter<Color>
{
    private const int HexLength = 7;

    public override Color Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new FargoValueJsonException(FargoErrorCodes.ValueColorInvalid, "Color must be a string.");
        }

        var value = reader.GetString();

        if (value is { Length: HexLength } && value[0] == '#'
            && int.TryParse(value.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb))
        {
            return Color.FromArgb(unchecked((int)0xFF000000) | rgb);
        }

        throw new FargoValueJsonException(FargoErrorCodes.ValueColorInvalid, "Color must be a hex string like '#RRGGBB'.");
    }

    public override void Write(Utf8JsonWriter writer, Color value, JsonSerializerOptions options)
        => writer.WriteStringValue($"#{value.R:X2}{value.G:X2}{value.B:X2}");
}
