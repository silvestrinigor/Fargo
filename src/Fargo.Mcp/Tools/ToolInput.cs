using System.Globalization;

namespace Fargo.Mcp.Tools;

/// <summary>
/// Parses the compact string tokens the tools accept for API value objects. Malformed input throws
/// <see cref="ArgumentException"/>, which the MCP SDK reports to the model as a tool error.
/// </summary>
internal static class ToolInput
{
    public const string PermissionCodes =
        "Permission (ActionType) ids; list them with fargo_metadata_get using catalog 'action-types'.";

    /// <summary>
    /// A measure token such as <c>25kg</c> or <c>10 cm</c>, sent to the API as text. The API checks the number and the
    /// unit; this only rejects an empty value.
    /// </summary>
    public static string Measure(string token, string parameterName)
    {
        var trimmed = (token ?? string.Empty).Trim();

        if (trimmed.Length == 0)
        {
            throw new ArgumentException(
                $"Invalid value for '{parameterName}': it is empty. Expected a number followed by a unit, e.g. '25 kg' or '10 cm'.");
        }

        return trimmed;
    }

    public static (Guid ArticleGuid, double? Quantity) ParseKitComponent(string token)
    {
        var (articleGuid, quantity) = SplitGuidAndNumber(token, "kit component", "quantity");

        return (articleGuid, quantity);
    }

    /// <summary>
    /// Parses <c>&lt;article-guid&gt;</c> or <c>&lt;article-guid&gt;:&lt;max-quantity&gt;</c>; a max quantity,
    /// when present, must be positive.
    /// </summary>
    public static (Guid ArticleGuid, double? MaxQuantity) ParseAllowedArticle(string token)
    {
        var (articleGuid, maxQuantity) = SplitGuidAndNumber(token, "allowed article", "maximum quantity");

        if (maxQuantity is <= 0)
        {
            throw new ArgumentException(
                $"The allowed article maximum quantity in '{token}' must be greater than zero.");
        }

        return (articleGuid, maxQuantity);
    }

    /// <summary>
    /// Returns <see langword="null"/> when empty, as the generated client expects nullable lists.
    /// </summary>
    public static List<Guid?>? ToGuidList(Guid[]? values) =>
        values is { Length: > 0 } ? [.. values.Select(v => (Guid?)v)] : null;

    /// <summary>
    /// Returns <see langword="null"/> when empty, as the generated client expects nullable lists.
    /// </summary>
    public static List<int?>? ToIntList(int[]? values) =>
        values is { Length: > 0 } ? [.. values.Select(v => (int?)v)] : null;

    /// <summary>
    /// Builds the partition-access set-list shared by the user, user-group and service-account set-partitions
    /// tools from read, write and deny GUID lists. <c>accessType</c> mirrors PartitionAccessType (Read = 1,
    /// ReadAndWrite = 2); a deny is sent as a ReadAndWrite record.
    /// </summary>
    public static List<Client.Models.PartitionAccessChange>? ToAccessChanges(
        Guid[]? grantRead, Guid[]? grantWrite, Guid[]? deny)
    {
        var changes = new List<Client.Models.PartitionAccessChange>();

        foreach (var guid in grantRead ?? [])
        {
            changes.Add(new Client.Models.PartitionAccessChange { PartitionGuid = guid, AccessType = 1, Deny = false });
        }

        foreach (var guid in grantWrite ?? [])
        {
            changes.Add(new Client.Models.PartitionAccessChange { PartitionGuid = guid, AccessType = 2, Deny = false });
        }

        foreach (var guid in deny ?? [])
        {
            changes.Add(new Client.Models.PartitionAccessChange { PartitionGuid = guid, AccessType = 2, Deny = true });
        }

        return changes.Count > 0 ? changes : null;
    }

    private static (Guid Guid, double? Number) SplitGuidAndNumber(string token, string what, string numberName)
    {
        var trimmed = (token ?? string.Empty).Trim();

        if (trimmed.Length == 0)
        {
            throw new ArgumentException($"A {what} cannot be empty.");
        }

        var separator = trimmed.LastIndexOf(':');

        string guidPart;
        double? number = null;

        if (separator < 0)
        {
            guidPart = trimmed;
        }
        else
        {
            guidPart = trimmed[..separator].Trim();
            var numberPart = trimmed[(separator + 1)..].Trim();

            if (numberPart.Length > 0)
            {
                if (!double.TryParse(numberPart, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
                {
                    throw new ArgumentException(
                        $"Invalid {what} {numberName} '{numberPart}' in '{trimmed}'. Expected a number.");
                }

                number = parsed;
            }
        }

        if (!Guid.TryParse(guidPart, out var guid))
        {
            throw new ArgumentException(
                $"Invalid {what} '{trimmed}'. Expected '<article-guid>' or '<article-guid>:<{numberName.Replace(' ', '-')}>'.");
        }

        return (guid, number);
    }
}
