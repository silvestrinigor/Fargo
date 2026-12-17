using Fargo.Web.Resources;
using Microsoft.Extensions.Localization;

namespace Fargo.Web.Partitions;

/// <summary>
/// Display text for the numeric enums of the partition contract, from <c>Resources/PartitionText.resx</c>.
/// </summary>
public static class PartitionLabels
{
    /// <summary>The partition event types, from <c>Fargo.Core.Events.PartitionEventType</c>.</summary>
    public static string EventType(IStringLocalizer<PartitionText> text, int value) => value switch
    {
        1 => text["Event_Created"],
        2 => text["Event_Edited"],
        3 => text["Event_ParentChanged"],
        _ => text["Event_Unknown"]
    };
}
