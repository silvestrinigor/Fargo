using Fargo.Core.Audits;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fargo.RestApi.JsonConverters;

public sealed class AuditValueJsonConverter : JsonConverter<AuditValue>
{
    public override AuditValue Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => ReadValue(ref reader);

    public override void Write(Utf8JsonWriter writer, AuditValue value, JsonSerializerOptions options)
        => WriteValue(writer, value);

    private static AuditValue ReadValue(ref Utf8JsonReader reader)
    {
        return reader.TokenType switch
        {
            JsonTokenType.String => new AuditValue.String(reader.GetString()!),
            JsonTokenType.Number when reader.TryGetDecimal(out var number) => new AuditValue.Number(number),
            JsonTokenType.Number => throw new JsonException("Audit number is outside the supported range."),
            JsonTokenType.True => new AuditValue.Boolean(true),
            JsonTokenType.False => new AuditValue.Boolean(false),
            JsonTokenType.Null => new AuditValue.Null(),
            JsonTokenType.StartObject => ReadObject(ref reader),
            JsonTokenType.StartArray => ReadArray(ref reader),
            _ => throw new JsonException($"Unexpected token '{reader.TokenType}' when reading {nameof(AuditValue)}.")
        };
    }

    private static AuditValue.Object ReadObject(ref Utf8JsonReader reader)
    {
        var values = new Dictionary<string, AuditValue>();

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return new AuditValue.Object(values);
            }

            var propertyName = reader.GetString()!;

            if (!reader.Read())
            {
                break;
            }

            values[propertyName] = ReadValue(ref reader);
        }

        throw new JsonException("Unexpected end of JSON while reading an audit object.");
    }

    private static AuditValue.Array ReadArray(ref Utf8JsonReader reader)
    {
        var values = new List<AuditValue>();

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray)
            {
                return new AuditValue.Array(values);
            }

            values.Add(ReadValue(ref reader));
        }

        throw new JsonException("Unexpected end of JSON while reading an audit array.");
    }

    private static void WriteValue(Utf8JsonWriter writer, AuditValue value)
    {
        switch (value)
        {
            case AuditValue.String s:
                writer.WriteStringValue(s.Value);
                break;

            case AuditValue.Number n:
                writer.WriteNumberValue(n.Value);
                break;

            case AuditValue.Boolean b:
                writer.WriteBooleanValue(b.Value);
                break;

            case AuditValue.Null:
                writer.WriteNullValue();
                break;

            case AuditValue.Object o:
                writer.WriteStartObject();

                foreach (var property in o.Value)
                {
                    writer.WritePropertyName(property.Key);
                    WriteValue(writer, property.Value);
                }

                writer.WriteEndObject();
                break;

            case AuditValue.Array a:
                writer.WriteStartArray();

                foreach (var item in a.Values)
                {
                    WriteValue(writer, item);
                }

                writer.WriteEndArray();
                break;

            default:
                throw new JsonException($"Unsupported {nameof(AuditValue)} type '{value.GetType()}'.");
        }
    }
}
