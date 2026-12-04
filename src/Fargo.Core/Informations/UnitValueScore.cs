using System.Globalization;

namespace Fargo.Core.Informations;

/// <summary>
/// An abstract relative value of one unit of an article, from <see cref="MinValue"/> to <see cref="MaxValue"/>.
/// It may reflect money or any criterion the user chooses; it is not an operational priority.
/// </summary>
public readonly record struct UnitValueScore
{
    public const int MinValue = 1;

    public const int MaxValue = 10;

    public int Value { get; }

    public UnitValueScore(int value)
    {
        if (value < MinValue || value > MaxValue)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                value,
                $"The unit value score must be between {MinValue} and {MaxValue}.");
        }

        Value = value;
    }

    public override string ToString()
        => Value.ToString(CultureInfo.InvariantCulture);

    public static implicit operator int(UnitValueScore score)
        => score.Value;

    public static explicit operator UnitValueScore(int value)
        => new(value);
}
