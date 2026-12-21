using Fargo.Client;
using Fargo.Client.Models;
using Fargo.Mcp.Authentication;
using ModelContextProtocol.Server;
using System.ComponentModel;
using System.Globalization;

namespace Fargo.Mcp.Tools;

[McpServerToolType]
public static class SettingTools
{
    [McpServerTool(Name = "fargo_settings_list")]
    [Description("List the run-time settings that are set: how long events (EventRetention, key 1) and audit logs (AuditLogRetention, key 2) are kept. A key with no entry is off, so nothing is deleted. EventRetention can have a general value (scope null) and one value per event type (scope, see fargo_metadata_get catalog 'event-types'); the scoped value wins. Values are durations such as 90.00:00:00. Requires the ReadSystem permission.")]
    public static async Task<IReadOnlyList<SettingSummary>> ListSettingsAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("Only return this key: 1 EventRetention, 2 AuditLogRetention.")] int? key = null,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var settings = await client.V1.System.Settings.GetAsync(request =>
        {
            if (key.HasValue)
            {
                request.QueryParameters.Key = key.Value;
            }
        }, cancellationToken);

        return settings?.Select(s => s.ToSummary()).ToArray() ?? [];
    }

    [McpServerTool(Name = "fargo_settings_set")]
    [Description("Set or turn off a retention setting. Key 1 EventRetention (optionally scoped to one event type) or 2 AuditLogRetention (no scope). Days between 1 and 36500; omit days to turn the setting off (keep forever, or use the general value again for a scope). Stock events of event-tracked articles are compacted into opening balances, which keeps the stock but loses the per-event detail and the stock before the cutoff. When data older than the new value exists, the next run deletes it and the server refuses unless acknowledgeDataLoss is true: confirm with the user before setting it. Requires the EditSystem permission; the change is audited.")]
    public static async Task<string> SetSettingAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The key: 1 EventRetention, 2 AuditLogRetention.")] int key,
        [Description("How many days to keep the data. Omit to turn the setting off.")] double? days = null,
        [Description("For EventRetention, the event type it applies to (see fargo_metadata_get catalog 'event-types'). Omit for every type.")] int? scope = null,
        [Description("Confirms that the next retention run deletes the data older than the new value. Only after the user agreed.")] bool acknowledgeDataLoss = false,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        await client.V1.System.Settings[key].PutAsync(
            new SettingSetDto
            {
                Scope = scope,
                Value = days is { } d ? TimeSpan.FromDays(d).ToString("c", CultureInfo.InvariantCulture) : null,
                AcknowledgeDataLoss = acknowledgeDataLoss,
            },
            cancellationToken: cancellationToken);

        return days is { } value
            ? $"Setting {key}{(scope is null ? "" : $" for event type {scope}")} set to {value.ToString(CultureInfo.InvariantCulture)} days."
            : $"Setting {key}{(scope is null ? "" : $" for event type {scope}")} turned off.";
    }
}
