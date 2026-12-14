using Fargo.Core.Common;
using Fargo.Core.Units;
using UnitsNet;

namespace Fargo.Core.Entities.Articles;

/// <summary>
/// The physical dimensions of an <see cref="Article"/>; each axis is optional.
/// </summary>
public class ArticleDimension
{
    public Guid ArticleGuid { get; private init; }

    public Article Article { get; private init; }

    // Each axis is stored as a value and a LengthUnitType; only the units in MeasurementUnits are accepted.
    private double? xValue;
    private LengthUnitType? xUnit;
    private double? yValue;
    private LengthUnitType? yUnit;
    private double? zValue;
    private LengthUnitType? zUnit;

    public Length? X => MeasurementUnits.ToLength(xValue, xUnit);

    public Length? Y => MeasurementUnits.ToLength(yValue, yUnit);

    public Length? Z => MeasurementUnits.ToLength(zValue, zUnit);

    // Required by EF Core.
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    private ArticleDimension() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

    internal ArticleDimension(Article article)
    {
        ArgumentNullException.ThrowIfNull(article);

        Article = article;
        ArticleGuid = article.Guid;
    }

    /// <summary>
    /// Replaces all three axes; passing <see langword="null"/> removes that measurement.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A given dimension is less than or equal to zero.
    /// </exception>
    /// <exception cref="FargoCoreException">A unit is not one of the defined length units.</exception>
    internal void SetDimensions(Length? lengthX, Length? lengthY, Length? lengthZ)
    {
        ValidateDimension(lengthX, nameof(lengthX));

        ValidateDimension(lengthY, nameof(lengthY));

        ValidateDimension(lengthZ, nameof(lengthZ));

        // Resolve every unit first, so an unsupported one changes nothing.
        var x = Store(lengthX);
        var y = Store(lengthY);
        var z = Store(lengthZ);

        (xValue, xUnit) = x;
        (yValue, yUnit) = y;
        (zValue, zUnit) = z;
    }

    private static (double? Value, LengthUnitType? Unit) Store(Length? length)
        => length is { } l ? (l.Value, MeasurementUnits.Of(l.Unit).Type) : (null, null);

    private static void ValidateDimension(Length? length, string paramName)
    {
        if (length is not null && length.Value <= Length.Zero)
        {
            throw new ArgumentOutOfRangeException(
                paramName,
                length,
                "Dimensions must be greater than zero.");
        }
    }
}
