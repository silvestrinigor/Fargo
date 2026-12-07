namespace Fargo.Core.Units;

/// <summary>
/// The volume units Fargo accepts. Stored as this number; the API uses the abbreviation in <see cref="MeasurementUnits"/>.
/// </summary>
/// <remarks>Members are append-only: a stored number must keep its meaning.</remarks>
public enum VolumeUnitType : short
{
    CubicMillimeter = 1,
    CubicCentimeter = 2,
    CubicMeter = 3,
    CubicInch = 4,
    CubicFoot = 5,
}
