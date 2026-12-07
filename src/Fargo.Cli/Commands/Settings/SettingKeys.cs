using Fargo.Cli.Output;

namespace Fargo.Cli.Commands.Settings;

internal static class SettingKeys
{
    /// <summary>
    /// Accepts a key by name, in any case and with or without dashes (event-retention), or by number.
    /// </summary>
    public static bool TryParse(string? value, out int key, out string error)
        => TryParse<SettingKey>(value, "setting key", out key, out error);

    /// <summary>
    /// Accepts an event type by name (user-group) or by number.
    /// </summary>
    public static bool TryParseScope(string? value, out int scope, out string error)
        => TryParse<EventType>(value, "event type", out scope, out error);

    /// <summary>
    /// For values already checked by a validator.
    /// </summary>
    public static int Parse(string value)
        => TryParse(value, out var key, out var error) ? key : throw new InvalidOperationException(error);

    /// <inheritdoc cref="Parse"/>
    public static int ParseScope(string value)
        => TryParseScope(value, out var scope, out var error) ? scope : throw new InvalidOperationException(error);

    private static bool TryParse<TEnum>(string? value, string what, out int result, out string error)
        where TEnum : struct, Enum
    {
        error = string.Empty;
        result = 0;

        if (int.TryParse(value, out result))
        {
            return true;
        }

        if (value is not null
            && Enum.TryParse<TEnum>(value.Replace("-", "", StringComparison.Ordinal), ignoreCase: true, out var parsed)
            && Enum.IsDefined(parsed))
        {
            result = Convert.ToInt32(parsed, System.Globalization.CultureInfo.InvariantCulture);

            return true;
        }

        error = $"Unknown {what} '{value}'. Use one of: "
            + string.Join(", ", Enum.GetNames<TEnum>().Select(EnumFormatting.ToKebabCase)) + ".";

        return false;
    }
}
