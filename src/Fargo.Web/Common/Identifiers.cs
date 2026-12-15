namespace Fargo.Web.Common;

/// <summary>
/// How identifiers are shown to people: upper case, for example <c>855692D4-C24C-47F9-820C-8CB87DA96FB8</c>.
/// </summary>
/// <remarks>
/// Only for display. URLs and API requests keep the default lower-case form.
/// </remarks>
public static class Identifiers
{
    public static string Display(Guid guid) => guid.ToString("D").ToUpperInvariant();
}