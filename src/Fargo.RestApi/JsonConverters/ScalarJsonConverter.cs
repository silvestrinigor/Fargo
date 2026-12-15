using Fargo.Core.Common;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using UnitsNet;
using UnitsNet.Units;

namespace Fargo.RestApi.JsonConverters;

public sealed class ScalarJsonConverter : JsonConverter<Scalar>
{
    public override Scalar Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number:
                return Scalar.From(reader.GetDouble(), ScalarUnit.Amount);

            case JsonTokenType.String:
                {
                    var text = reader.GetString()!;

                    if (double.TryParse(
                            text,
                            NumberStyles.Float,
                            CultureInfo.InvariantCulture,
                            out var value))
                    {
                        return Scalar.From(value, ScalarUnit.Amount);
                    }

                    try
                    {
                        return Scalar.Parse(text);
                    }
                    catch (Exception ex)
                    {
                        throw new FargoValueJsonException(FargoErrorCodes.ValueScalarInvalid, $"Invalid scalar '{text}'.", innerException: ex);
                    }
                }

            default:
                throw new FargoValueJsonException(FargoErrorCodes.ValueScalarInvalid, "Scalar must be a number or string.");
        }
    }

    public override void Write(Utf8JsonWriter writer, Scalar value, JsonSerializerOptions options)
    {
        if (value.Unit == ScalarUnit.Amount)
        {
            writer.WriteNumberValue(value.Value);
        }
        else
        {
            writer.WriteStringValue($"{value.Value} {Scalar.GetAbbreviation(value.Unit)}");
        }
    }
}
