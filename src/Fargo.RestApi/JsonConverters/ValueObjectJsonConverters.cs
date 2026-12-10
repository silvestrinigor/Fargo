using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fargo.RestApi.JsonConverters;

/// <summary>
/// A validated value object that travels as a JSON string. The domain constructor is the only validation: when it
/// throws <see cref="ArgumentException"/> the request is rejected as invalid JSON input (HTTP 400).
/// </summary>
public sealed class StringValueJsonConverter<T>(Func<string, T> create, Func<T, string> unwrap) : JsonConverter<T>
    where T : struct
{
    private static readonly string TypeName = typeof(T).Name;

    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException($"{TypeName} must be a string.");
        }

        try
        {
            return create(reader.GetString()!);
        }
        catch (ArgumentException ex)
        {
            throw new JsonException($"Invalid {TypeName}: {ex.Message}", ex);
        }
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        => writer.WriteStringValue(unwrap(value));
}

/// <summary>
/// A validated value object that travels as a JSON integer. Fractions and numbers outside the 32-bit range are
/// rejected as invalid JSON input (HTTP 400).
/// </summary>
public sealed class Int32ValueJsonConverter<T>(Func<int, T> create, Func<T, int> unwrap) : JsonConverter<T>
    where T : struct
{
    private static readonly string TypeName = typeof(T).Name;

    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out var value))
        {
            throw new JsonException($"{TypeName} must be an integer.");
        }

        try
        {
            return create(value);
        }
        catch (ArgumentException ex)
        {
            throw new JsonException($"Invalid {TypeName}: {ex.Message}", ex);
        }
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        => writer.WriteNumberValue(unwrap(value));
}
