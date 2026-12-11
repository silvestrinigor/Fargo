using Fargo.Application.Abstractions;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using UnitsNet;

namespace Fargo.Application.Idempotency;

/// <summary>
/// A stable fingerprint of an idempotent request, so a retry that reuses the key with a changed request is
/// rejected instead of answered with the first result.
/// </summary>
/// <remarks>
/// The command is serialized to canonical JSON and hashed with SHA-256. The idempotency key itself is left out,
/// because it is the lookup, not part of the request. The same deployed binary produces the same fingerprint for
/// the same request, which is all a replay needs; the value is not compared across different builds.
/// </remarks>
internal static class IdempotencyFingerprint
{
    private static readonly JsonSerializerOptions Options = BuildOptions();

    public static string Compute(IIdempotentCommand command)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(command, command.GetType(), Options);

        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    private static JsonSerializerOptions BuildOptions()
    {
        var options = new JsonSerializerOptions
        {
            TypeInfoResolver = new DefaultJsonTypeInfoResolver
            {
                Modifiers = { DropIdempotencyKey },
            },
        };

        options.Converters.Add(new ScalarFingerprintConverter());

        return options;
    }

    // The key is the lookup, not part of the request, so two retries that differ only by key must hash alike.
    private static void DropIdempotencyKey(JsonTypeInfo typeInfo)
    {
        if (!typeof(IIdempotentCommand).IsAssignableFrom(typeInfo.Type))
        {
            return;
        }

        for (var i = typeInfo.Properties.Count - 1; i >= 0; i--)
        {
            if (string.Equals(
                    typeInfo.Properties[i].Name,
                    nameof(IIdempotentCommand.IdempotencyKey),
                    StringComparison.Ordinal))
            {
                typeInfo.Properties.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// Serializes a <see cref="Scalar"/> by value and unit only, so the fingerprint does not depend on the
    /// unit's computed conversions.
    /// </summary>
    private sealed class ScalarFingerprintConverter : JsonConverter<Scalar>
    {
        public override Scalar Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            => throw new NotSupportedException("The fingerprint serializer only writes.");

        public override void Write(Utf8JsonWriter writer, Scalar value, JsonSerializerOptions options)
            => writer.WriteStringValue(
                $"{value.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)}:{(int)value.Unit}");
    }
}
