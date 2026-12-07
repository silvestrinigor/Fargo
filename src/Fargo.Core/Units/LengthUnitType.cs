namespace Fargo.Core.Units;

/// <summary>
/// The length units Fargo accepts. Stored as this number; the API uses the abbreviation in
/// <see cref="MeasurementUnits"/>.
/// </summary>
/// <remarks>Members are append-only: a stored number must keep its meaning.</remarks>
public enum LengthUnitType : short
{
    Millimeter = 1,
    Centimeter = 2,
    Meter = 3,
    Inch = 4,
    Foot = 5,
}
