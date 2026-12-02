using Fargo.Core.Common;
using UnitsNet.Units;

namespace Fargo.Core.Units;

/// <param name="Abbreviation">The one spelling the API writes, and accepts in any case.</param>
/// <param name="GramsPerUnit">Factor to the base unit, used for the stored <c>*_in_grams</c> columns.</param>
public sealed record MassUnitDefinition(MassUnitType Type, MassUnit UnitsNetUnit, string Abbreviation, string Name, double GramsPerUnit);

/// <param name="Abbreviation">The one spelling the API writes, and accepts in any case.</param>
/// <param name="MillimetersPerUnit">Factor to the base unit, used for the stored <c>*_in_millimeters</c> columns.</param>
public sealed record LengthUnitDefinition(LengthUnitType Type, LengthUnit UnitsNetUnit, string Abbreviation, string Name, double MillimetersPerUnit);

/// <param name="Abbreviation">The one spelling the API writes, and accepts in any case.</param>
/// <param name="SquareMillimetersPerUnit">Factor to the base unit, used for the stored <c>*_in_square_millimeters</c> columns.</param>
public sealed record AreaUnitDefinition(AreaUnitType Type, AreaUnit UnitsNetUnit, string Abbreviation, string Name, double SquareMillimetersPerUnit);

/// <summary>
/// The defined mass, length and area units: the only ones accepted, their abbreviations, and how they map to UnitsNet, which
/// the code keeps using for arithmetic.
/// </summary>
/// <remarks>
/// The API, the CLI, the MCP server and the database migration all read this table, so a unit means the same thing
/// everywhere. The numbers (<see cref="MassUnitType"/>, <see cref="LengthUnitType"/>) are only stored; they never reach
/// a request or a response.
/// </remarks>
public static class MeasurementUnits
{
    public static IReadOnlyList<MassUnitDefinition> Mass { get; } =
    [
        new(MassUnitType.Milligram, MassUnit.Milligram, "mg", "Milligram", 0.001),
        new(MassUnitType.Gram, MassUnit.Gram, "g", "Gram", 1),
        new(MassUnitType.Kilogram, MassUnit.Kilogram, "kg", "Kilogram", 1_000),
        new(MassUnitType.Tonne, MassUnit.Tonne, "t", "Tonne", 1_000_000),
        new(MassUnitType.Ounce, MassUnit.Ounce, "oz", "Ounce", 28.349523125),
        new(MassUnitType.Pound, MassUnit.Pound, "lb", "Pound", 453.59237),
    ];

    public static IReadOnlyList<LengthUnitDefinition> Length { get; } =
    [
        new(LengthUnitType.Millimeter, LengthUnit.Millimeter, "mm", "Millimeter", 1),
        new(LengthUnitType.Centimeter, LengthUnit.Centimeter, "cm", "Centimeter", 10),
        new(LengthUnitType.Meter, LengthUnit.Meter, "m", "Meter", 1_000),
        new(LengthUnitType.Inch, LengthUnit.Inch, "in", "Inch", 25.4),
        new(LengthUnitType.Foot, LengthUnit.Foot, "ft", "Foot", 304.8),
    ];

    public static IReadOnlyList<AreaUnitDefinition> Area { get; } =
    [
        new(AreaUnitType.SquareMillimeter, AreaUnit.SquareMillimeter, "mm2", "Square millimeter", 1),
        new(AreaUnitType.SquareCentimeter, AreaUnit.SquareCentimeter, "cm2", "Square centimeter", 100),
        new(AreaUnitType.SquareMeter, AreaUnit.SquareMeter, "m2", "Square meter", 1_000_000),
        new(AreaUnitType.SquareInch, AreaUnit.SquareInch, "in2", "Square inch", 645.16),
        new(AreaUnitType.SquareFoot, AreaUnit.SquareFoot, "ft2", "Square foot", 92_903.04),
    ];

    /// <summary>The accepted mass abbreviations, for error messages and help: <c>mg, g, kg, t, oz, lb</c>.</summary>
    public static string MassAbbreviations { get; } = string.Join(", ", Mass.Select(u => u.Abbreviation));

    /// <summary>The accepted length abbreviations: <c>mm, cm, m, in, ft</c>.</summary>
    public static string LengthAbbreviations { get; } = string.Join(", ", Length.Select(u => u.Abbreviation));

    /// <summary>The accepted area abbreviations: <c>mm2, cm2, m2, in2, ft2</c>.</summary>
    public static string AreaAbbreviations { get; } = string.Join(", ", Area.Select(u => u.Abbreviation));

    /// <summary>Accepts the abbreviation in any case; anything else, including a number, is rejected.</summary>
    public static bool TryParseMass(string? abbreviation, out MassUnitDefinition unit)
    {
        unit = Mass.FirstOrDefault(u => string.Equals(u.Abbreviation, abbreviation?.Trim(), StringComparison.OrdinalIgnoreCase))!;

        return unit is not null;
    }

    /// <inheritdoc cref="TryParseMass"/>
    public static bool TryParseLength(string? abbreviation, out LengthUnitDefinition unit)
    {
        unit = Length.FirstOrDefault(u => string.Equals(u.Abbreviation, abbreviation?.Trim(), StringComparison.OrdinalIgnoreCase))!;

        return unit is not null;
    }

    /// <inheritdoc cref="TryParseMass"/>
    public static bool TryParseArea(string? abbreviation, out AreaUnitDefinition unit)
    {
        unit = Area.FirstOrDefault(u => string.Equals(u.Abbreviation, abbreviation?.Trim(), StringComparison.OrdinalIgnoreCase))!;

        return unit is not null;
    }

    /// <exception cref="FargoCoreException">The UnitsNet unit is not one of the defined mass units.</exception>
    public static MassUnitDefinition Of(MassUnit unit)
        => Mass.FirstOrDefault(u => u.UnitsNetUnit == unit)
            ?? throw new FargoCoreException(
                $"The mass unit '{unit}' is not supported. Use one of: {MassAbbreviations}.",
                FargoErrorType.InvalidOperation);

    /// <exception cref="FargoCoreException">The UnitsNet unit is not one of the defined length units.</exception>
    public static LengthUnitDefinition Of(LengthUnit unit)
        => Length.FirstOrDefault(u => u.UnitsNetUnit == unit)
            ?? throw new FargoCoreException(
                $"The length unit '{unit}' is not supported. Use one of: {LengthAbbreviations}.",
                FargoErrorType.InvalidOperation);

    /// <exception cref="FargoCoreException">The UnitsNet unit is not one of the defined area units.</exception>
    public static AreaUnitDefinition Of(AreaUnit unit)
        => Area.FirstOrDefault(u => u.UnitsNetUnit == unit)
            ?? throw new FargoCoreException(
                $"The area unit '{unit}' is not supported. Use one of: {AreaAbbreviations}.",
                FargoErrorType.InvalidOperation);

    public static AreaUnitDefinition Of(AreaUnitType type)
        => Area.FirstOrDefault(u => u.Type == type)
            ?? throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown area unit type.");

    public static MassUnitDefinition Of(MassUnitType type)
        => Mass.FirstOrDefault(u => u.Type == type)
            ?? throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown mass unit type.");

    public static LengthUnitDefinition Of(LengthUnitType type)
        => Length.FirstOrDefault(u => u.Type == type)
            ?? throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown length unit type.");

    /// <summary>
    /// Rebuilds a stored measurement. <see langword="null"/> when either part is missing.
    /// </summary>
    public static UnitsNet.Mass? ToMass(double? value, MassUnitType? unit)
        => value is { } v && unit is { } u ? UnitsNet.Mass.From(v, Of(u).UnitsNetUnit) : null;

    /// <inheritdoc cref="ToMass"/>
    public static UnitsNet.Area? ToArea(double? value, AreaUnitType? unit)
        => value is { } v && unit is { } u ? UnitsNet.Area.From(v, Of(u).UnitsNetUnit) : null;

    /// <inheritdoc cref="ToMass"/>
    public static UnitsNet.Length? ToLength(double? value, LengthUnitType? unit)
        => value is { } v && unit is { } u ? UnitsNet.Length.From(v, Of(u).UnitsNetUnit) : null;
}