namespace Fargo.Core.Units;

/// <summary>
/// The mass units Fargo accepts. Stored as this number; the API uses the abbreviation in <see cref="MeasurementUnits"/>.
/// </summary>
/// <remarks>Members are append-only: a stored number must keep its meaning.</remarks>
public enum MassUnitType : short
{
    Milligram = 1,
    Gram = 2,
    Kilogram = 3,
    Tonne = 4,
    Ounce = 5,
    Pound = 6,
}
