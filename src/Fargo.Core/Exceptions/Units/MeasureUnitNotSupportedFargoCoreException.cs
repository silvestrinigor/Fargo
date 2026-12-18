using Fargo.Core.Common;
using UnitsNet.Units;

namespace Fargo.Core.Exceptions.Units;

/// <summary>
/// A UnitsNet unit that is not one of the defined units. Each kind of measure has its own subclass and code.
/// </summary>
/// <param name="units">The abbreviations of the defined units, comma separated.</param>
public abstract class MeasureUnitNotSupportedFargoCoreException(string code, string message, string unit, string units)
    : FargoCoreException(code, message, FargoErrorType.InvalidOperation)
{
    public string Unit { get; } = unit;

    public string Units { get; } = units;
}

/// <summary>A mass unit that is not defined.</summary>
public sealed class MassUnitNotSupportedFargoCoreException(MassUnit unit, string units)
    : MeasureUnitNotSupportedFargoCoreException(
        FargoErrorCodes.MeasureMassUnitNotSupported,
        $"The mass unit '{unit}' is not supported. Use one of: {units}.",
        unit.ToString(),
        units);

/// <summary>A length unit that is not defined.</summary>
public sealed class LengthUnitNotSupportedFargoCoreException(LengthUnit unit, string units)
    : MeasureUnitNotSupportedFargoCoreException(
        FargoErrorCodes.MeasureLengthUnitNotSupported,
        $"The length unit '{unit}' is not supported. Use one of: {units}.",
        unit.ToString(),
        units);

/// <summary>A volume unit that is not defined.</summary>
public sealed class VolumeUnitNotSupportedFargoCoreException(VolumeUnit unit, string units)
    : MeasureUnitNotSupportedFargoCoreException(
        FargoErrorCodes.MeasureVolumeUnitNotSupported,
        $"The volume unit '{unit}' is not supported. Use one of: {units}.",
        unit.ToString(),
        units);
