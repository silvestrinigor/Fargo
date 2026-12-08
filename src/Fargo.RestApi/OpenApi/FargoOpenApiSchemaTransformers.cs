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

public static class FargoOpenApiSchemaTransformers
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
    public static void ApplyFargoTypes(OpenApiSchema schema, Type? jsonTypeInfo)
    {
        var type = jsonTypeInfo is null
            ? null
            : Nullable.GetUnderlyingType(jsonTypeInfo) ?? jsonTypeInfo;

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
            schema.Example = JsonValue.Create("#FFFFFF");
        }

        // UnitsNet quantities are serialized as { "value": number, "unit": string }.

        if (type == typeof(Mass))
        {
            schema.Type = JsonSchemaType.Object;
            schema.Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["value"] = new OpenApiSchema { Type = JsonSchemaType.Number },
                ["unit"] = new OpenApiSchema { Type = JsonSchemaType.String, Example = JsonValue.Create("kg"), Description = "One of: " + MeasurementUnits.MassAbbreviations + ". Accepted in any case; responses use this spelling. Listed by GET /v1/metadata/mass-units." }
            };
            schema.Required = new HashSet<string> { "value", "unit" };
        }

        if (type == typeof(Length))
        {
            schema.Type = JsonSchemaType.Object;
            schema.Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["value"] = new OpenApiSchema { Type = JsonSchemaType.Number },
                ["unit"] = new OpenApiSchema { Type = JsonSchemaType.String, Example = JsonValue.Create("cm"), Description = "One of: " + MeasurementUnits.LengthAbbreviations + ". Accepted in any case; responses use this spelling. Listed by GET /v1/metadata/length-units." }
            };
            schema.Required = new HashSet<string> { "value", "unit" };
        }

        if (type == typeof(Volume))
        {
            schema.Type = JsonSchemaType.Object;
            schema.Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["value"] = new OpenApiSchema { Type = JsonSchemaType.Number },
                ["unit"] = new OpenApiSchema { Type = JsonSchemaType.String, Example = JsonValue.Create("m3"), Description = "One of: " + MeasurementUnits.VolumeAbbreviations + ". Accepted in any case; responses use this spelling. Listed by GET /v1/metadata/volume-units." }
            };
            schema.Required = new HashSet<string> { "value", "unit" };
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

    public static void ApplyFargoParameters(OpenApiSchema schema, Type? parameterType)
    {
        if (parameterType == typeof(ExternalId))
        {
            schema.Type = JsonSchemaType.String;
            schema.MinLength = ExternalId.MinLength;
            schema.MaxLength = ExternalId.MaxLength;
            schema.Example = JsonValue.Create("7891234567895");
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
