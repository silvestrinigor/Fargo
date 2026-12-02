namespace Fargo.Core.Units;

/// <summary>
/// The area units Fargo accepts. Stored as this number; the API uses the abbreviation in <see cref="MeasurementUnits"/>.
/// </summary>
/// <remarks>Members are append-only: a stored number must keep its meaning.</remarks>
public enum AreaUnitType : short
{
    SquareMillimeter = 1,
    SquareCentimeter = 2,
    SquareMeter = 3,
    SquareInch = 4,
    SquareFoot = 5,
}