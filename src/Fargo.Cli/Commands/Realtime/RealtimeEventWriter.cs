using Fargo.RealtimeHub.Contracts;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Fargo.Cli.Commands.Realtime;

/// <summary>
/// Formats pushed changes for the terminal: a block per change with every field the real-time service sent, or JSON
/// (one object per line, for piping into other tools). Nothing is read from the API, so the service decides how much
/// is shown: the name and details are there only when the user may read them.
/// </summary>
internal static class RealtimeEventWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private const int LabelWidth = 9;

    // Details start under the event type, after "yyyy-MM-dd HH:mm:ssZ  ".
    private static readonly string DetailIndent = new(' ', 22);

    private static readonly Dictionary<string, string> DataLabels = new()
    {
        ["changedFields"] = "changed",
        ["articleGuid"] = "article",
        ["itemGuid"] = "item",
        ["fromItemContainerGuid"] = "from",
        ["toItemContainerGuid"] = "to",
        ["usedMass"] = "used",
        ["maxMass"] = "max",
        ["producedAt"] = "produced",
    };

    public static string FormatText(EntityChangedNotification notification)
    {
        var header = string.Create(
            CultureInfo.InvariantCulture,
            $"{notification.OccurredAt.UtcDateTime:yyyy-MM-dd HH:mm:ss}Z  {notification.EventType}");

        var lines = new List<string>
        {
            notification.Data?["name"] is { } name ? $"{header}  {name}" : header,
            Field("entity", notification.EntityType),
            Field("guid", notification.Guid.ToString()),
            Field("change", notification.ChangeType),
            Field("by", notification.ActorGuid.ToString()),
        };

        lines.AddRange(DataFields(notification.Data).Select(field => Field(field.Label, field.Value)));

        return string.Join(Environment.NewLine, lines);
    }

    public static string FormatJson(EntityChangedNotification notification)
        => JsonSerializer.Serialize(notification, JsonOptions);

    private static IEnumerable<(string Label, string Value)> DataFields(JsonObject? data)
    {
        if (data is null)
        {
            yield break;
        }

        foreach (var (key, value) in data)
        {
            switch (key)
            {
                case "name" or "previousBand":
                    break;

                case "newBand":
                    yield return ("capacity", $"{Describe(data["previousBand"])} -> {Describe(value)}");
                    break;

                default:
                    yield return (DataLabels.GetValueOrDefault(key, key), Describe(value));
                    break;
            }
        }
    }

    // A measurement is an object with a value and a unit, a list is a list of names, anything else is shown as sent.
    private static string Describe(JsonNode? node) => node switch
    {
        null => string.Empty,
        JsonArray array => string.Join(", ", array.Select(Describe)),
        JsonObject { Count: 2 } measurement when measurement["value"] is { } value && measurement["unit"] is { } unit
            => $"{Describe(value)} {Describe(unit)}",
        _ => node.ToString(),
    };

    private static string Field(string label, string value)
        => DetailIndent + label.PadRight(LabelWidth) + "  " + value;
}
