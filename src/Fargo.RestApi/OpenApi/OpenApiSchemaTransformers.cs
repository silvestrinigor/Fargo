using Fargo.Application.Common.Paging;
using Fargo.Core.Identity.Credentials;
using Fargo.Core.Identity.Tokens;
using Fargo.Core.Informations;
using Fargo.Core.Units;
using Microsoft.OpenApi;
using System.Drawing;
using System.Text.Json.Nodes;
using UnitsNet;

namespace Fargo.RestApi.OpenApi;

public static class OpenApiSchemaTransformers
{
    /// <summary>
    /// Replaces a nullable property that references an integer or string schema (a nullable enum, such as
    /// <c>EventType?</c>, or a nullable value object, such as <c>ExternalId?</c>) with the plain nullable type. The
    /// generator writes it as <c>oneOf: [null, $ref]</c>, which Kiota turns into an empty object class; every other
    /// enum already reaches clients as an integer.
    /// </summary>
    public static void InlineNullableIntegerReferences(OpenApiDocument document)
    {
        if (document.Components?.Schemas is not { } schemas)
        {
            return;
        }

        foreach (var component in schemas.Values)
        {
            if (component is not OpenApiSchema { Properties: { } properties })
            {
                continue;
            }

            foreach (var (name, property) in properties.ToList())
            {
                if (property is not OpenApiSchema { OneOf: { Count: 2 } oneOf } wrapper
                    || !oneOf.Any(s => s.Type == JsonSchemaType.Null)
                    || oneOf.OfType<OpenApiSchemaReference>().SingleOrDefault() is not { } reference
                    || reference.Reference.Id is not { } id
                    || !schemas.TryGetValue(id, out var target)
                    || (target.Type != JsonSchemaType.Integer && target.Type != JsonSchemaType.String))
                {
                    continue;
                }

                var inlined = new OpenApiSchema
                {
                    Type = target.Type | JsonSchemaType.Null,
                    Description = reference.Description ?? wrapper.Description ?? target.Description,
                };

                if (target.Type == JsonSchemaType.String)
                {
                    inlined.MinLength = target.MinLength;
                    inlined.MaxLength = target.MaxLength;
                    inlined.Pattern = target.Pattern;
                    inlined.Format = target.Format;
                }

                properties[name] = inlined;
            }
        }
    }

    /// <summary>
    /// Unwraps <see cref="Nullable{T}"/> first, so <c>Name</c> and <c>Name?</c> resolve to the same rules.
    /// </summary>
    /// <summary>
    /// Documents the extensions the API adds to every error response, so generated clients can read them.
    /// </summary>
    private static void ApplyFargoProblemDetails(OpenApiSchema schema)
    {
        schema.Properties ??= new Dictionary<string, IOpenApiSchema>();

        schema.Properties["traceId"] = new OpenApiSchema
        {
            Type = JsonSchemaType.String,
            Description = "Identifies the request in the server logs."
        };

        schema.Properties["errorType"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Integer | JsonSchemaType.Null,
            Description = "The coarse kind of error (FargoErrorType), when the error has one."
        };

        schema.Properties["errorCode"] = new OpenApiSchema
        {
            Type = JsonSchemaType.String,
            Description = "A stable code a client words the error by, listed by GET /v1/metadata/error-codes. A client falls back to errorType and the status for a code it does not know."
        };

        schema.Properties["parameters"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Object | JsonSchemaType.Null,
            AdditionalPropertiesAllowed = true,
            Description = "The values the error reports with its code, by name."
        };

        schema.Properties["errorDetails"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Array | JsonSchemaType.Null,
            Description = "For an invalid request body, one entry per invalid field.",
            Items = new OpenApiSchema
            {
                Type = JsonSchemaType.Object,
                Properties = new Dictionary<string, IOpenApiSchema>
                {
                    ["field"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "The field, as a JSON path below the body, such as dimension.lengthX." },
                    ["code"] = new OpenApiSchema { Type = JsonSchemaType.String },
                    ["parameters"] = new OpenApiSchema { Type = JsonSchemaType.Object, AdditionalPropertiesAllowed = true }
                }
            }
        };
    }

    public static void ApplyFargoTypes(OpenApiSchema schema, Type? jsonTypeInfo)
    {
        var type = jsonTypeInfo is null
            ? null
            : Nullable.GetUnderlyingType(jsonTypeInfo) ?? jsonTypeInfo;

        if (type == typeof(Microsoft.AspNetCore.Mvc.ProblemDetails))
        {
            ApplyFargoProblemDetails(schema);
        }

        if (type == typeof(Name))
        {
            schema.Type = JsonSchemaType.String;
            schema.MinLength = Name.MinLength;
            schema.MaxLength = Name.MaxLength;
        }

        if (type == typeof(FirstName))
        {
            schema.Type = JsonSchemaType.String;
            schema.MinLength = FirstName.MinLength;
            schema.MaxLength = FirstName.MaxLength;
        }

        if (type == typeof(LastName))
        {
            schema.Type = JsonSchemaType.String;
            schema.MinLength = LastName.MinLength;
            schema.MaxLength = LastName.MaxLength;
        }

        if (type == typeof(Description))
        {
            schema.Type = JsonSchemaType.String;
            schema.MaxLength = Description.MaxLength;
        }

        if (type == typeof(Nameid))
        {
            schema.Type = JsonSchemaType.String;
            schema.MinLength = Nameid.MinLength;
            schema.MaxLength = Nameid.MaxLength;
            schema.Pattern = @"^[a-z0-9][a-z0-9._-]*[a-z0-9]$";
        }

        if (type == typeof(UnitValueScore))
        {
            schema.Type = JsonSchemaType.Integer;
            schema.Minimum = UnitValueScore.MinValue.ToString();
            schema.Maximum = UnitValueScore.MaxValue.ToString();
        }

        if (type == typeof(Password))
        {
            schema.Type = JsonSchemaType.String;
            schema.Format = "password";
            schema.MinLength = Password.MinLength;
            schema.MaxLength = Password.MaxLength;
        }

        if (type == typeof(Token))
        {
            schema.Type = JsonSchemaType.String;
            schema.MinLength = Token.MinLength;
            schema.MaxLength = Token.MaxLength;
        }

        if (type == typeof(ExternalId))
        {
            schema.Type = JsonSchemaType.String;
            schema.MinLength = ExternalId.MinLength;
            schema.MaxLength = ExternalId.MaxLength;
        }

        // Serialized as a CSS hex color string, e.g. "#RRGGBB".

        if (type == typeof(Color))
        {
            schema.Type = JsonSchemaType.String;
            schema.Pattern = @"^#[0-9a-fA-F]{6}$";
            schema.Examples = [JsonValue.Create("#FFFFFF")];
        }

        // Mass, length and volume are text: a number and a unit, such as "2.5 kg".

        if (type == typeof(Mass))
        {
            ApplyMeasurement(schema, "2.5 kg", MeasurementUnits.MassAbbreviations, "mass-units");
        }

        if (type == typeof(Length))
        {
            ApplyMeasurement(schema, "10 cm", MeasurementUnits.LengthAbbreviations, "length-units");
        }

        if (type == typeof(Volume))
        {
            ApplyMeasurement(schema, "1.5 m3", MeasurementUnits.VolumeAbbreviations, "volume-units");
        }
        // Scalar is a plain number (default unit) or a "<value> <unit>" string.

        if (type == typeof(Scalar))
        {
            schema.OneOf =
            [
                new OpenApiSchema { Type = JsonSchemaType.Number },
                new OpenApiSchema { Type = JsonSchemaType.String }
            ];
        }
    }

    /// <summary>
    /// A measurement is a string, not an object. There is no pattern: the units are accepted in any case, which a JSON
    /// Schema pattern cannot say.
    /// </summary>
    private static void ApplyMeasurement(OpenApiSchema schema, string example, string units, string catalog)
    {
        schema.Type = JsonSchemaType.String;
        schema.Examples = [JsonValue.Create(example)];
        schema.Description = $"A number and a unit, written as text, for example \"{example}\". Units: {units}. The unit is accepted in any case and the space is optional; responses use the spelling shown here. Listed by GET /v1/metadata/{catalog}.";
    }
    public static void ApplyFargoParameters(OpenApiSchema schema, Type? parameterType)
    {
        if (parameterType == typeof(ExternalId))
        {
            schema.Type = JsonSchemaType.String;
            schema.MinLength = ExternalId.MinLength;
            schema.MaxLength = ExternalId.MaxLength;
            schema.Examples = [JsonValue.Create("7891234567895")];
        }

        if (parameterType == typeof(Page?))
        {
            schema.Type = JsonSchemaType.Integer;
            schema.Minimum = Page.MinValue.ToString();
            schema.Default = JsonValue.Create(Page.FirstPage.Value);
        }

        if (parameterType == typeof(Limit?))
        {
            schema.Type = JsonSchemaType.Integer;
            schema.Minimum = Limit.MinValue.ToString();
            schema.Maximum = Limit.MaxValue.ToString();
            schema.Default = JsonValue.Create(Limit.MaxLimit.Value);
        }
    }
}
