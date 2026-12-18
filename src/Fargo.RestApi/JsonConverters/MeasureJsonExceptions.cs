using Fargo.Core.Common;

namespace Fargo.RestApi.JsonConverters;

/// <summary>
/// A measurement that is not text with a number and a unit.
/// </summary>
/// <param name="typeName">The kind of measure, such as <c>Mass</c>.</param>
/// <param name="units">The accepted unit abbreviations, comma separated.</param>
public sealed class MeasureInvalidJsonException(string typeName, string example, string units)
    : FargoValueJsonException(
        FargoErrorCodes.ValueMeasureInvalid,
        $"{typeName} must be text with a number and a unit, such as '{example}'. Use one of: {units}.")
{
    public string TypeName { get; } = typeName;

    public string Units { get; } = units;
}

/// <summary>
/// A measurement with a unit that is not accepted.
/// </summary>
/// <param name="typeName">The kind of measure, such as <c>Mass</c>.</param>
/// <param name="unit">The unit as the request gave it.</param>
/// <param name="units">The accepted unit abbreviations, comma separated.</param>
public sealed class MeasureUnitInvalidJsonException(string typeName, string unit, string units)
    : FargoValueJsonException(
        FargoErrorCodes.ValueMeasureUnitInvalid,
        $"{typeName} unit '{unit}' is not valid. Use one of: {units}.")
{
    public string TypeName { get; } = typeName;

    public string Unit { get; } = unit;

    public string Units { get; } = units;
}
