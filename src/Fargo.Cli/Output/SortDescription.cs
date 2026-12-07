using Fargo.Client.Models;

namespace Fargo.Cli.Output;

public static class SortDescription
{
    /// <summary>
    /// Text such as "occurredat descending", or <see langword="null"/> when the server reported no sort.
    /// </summary>
    public static string? Describe(Sort? sort)
    {
        if (sort?.Field is not { Length: > 0 } field)
        {
            return null;
        }

        var direction = sort.Direction == SortDirection.Descending ? "descending" : "ascending";

        return $"{field} {direction}";
    }
}
