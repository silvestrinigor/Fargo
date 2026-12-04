using System.Diagnostics.CodeAnalysis;

namespace Fargo.Core.Informations;

/// <summary>
/// An identifier assigned by another system, such as a barcode or an ERP key. It is compared case-sensitively
/// and has between <see cref="MinLength"/> and <see cref="MaxLength"/> characters.
/// </summary>
/// <remarks>
/// It cannot contain '/', control characters, or leading and trailing whitespace.
/// </remarks>
public readonly struct ExternalId : IEquatable<ExternalId>, IParsable<ExternalId>
{
    public const int MaxLength = 128;

    public const int MinLength = 1;

    public string Value { get; } = "0";

    public ExternalId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException(
                "ExternalId cannot be null, empty, or whitespace.",
                nameof(value));
        }

        if (value.Length < MinLength || value.Length > MaxLength)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                value,
                $"ExternalId length must be between {MinLength} and {MaxLength} characters.");
        }

        if (value != value.Trim())
        {
            throw new ArgumentException(
                "ExternalId cannot start or end with whitespace.",
                nameof(value));
        }

        if (value.Any(char.IsControl) || value.Contains('/'))
        {
            throw new ArgumentException(
                "ExternalId cannot contain '/' or control characters.",
                nameof(value));
        }

        Value = value;
    }

    public static ExternalId FromString(string value)
        => new(value);

    public override string ToString()
        => Value;

    public bool Equals(ExternalId other)
        => string.Equals(Value, other.Value, StringComparison.Ordinal);

    public override bool Equals(object? obj)
        => obj is ExternalId other && Equals(other);

    public override int GetHashCode()
        => Value.GetHashCode(StringComparison.Ordinal);

    public static bool operator ==(ExternalId left, ExternalId right)
        => left.Equals(right);

    public static bool operator !=(ExternalId left, ExternalId right)
        => !left.Equals(right);

    public static implicit operator string(ExternalId externalId)
        => externalId.Value;

    public static explicit operator ExternalId(string value)
        => new(value);

    public static ExternalId Parse(string s, IFormatProvider? provider)
        => new(s);

    public static bool TryParse(
        [NotNullWhen(true)] string? s,
        IFormatProvider? provider,
        out ExternalId result)
    {
        try
        {
            result = new ExternalId(s!);
            return true;
        }
        catch
        {
            result = default;
            return false;
        }
    }
}
