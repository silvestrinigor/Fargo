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
    [Description("List the retention settings that are set: how long stock events (StockEventRetention, key 3) and audit logs (AuditLogRetention, key 2) are kept. A key with no entry is off, so the data is kept forever. Other kinds of event are not kept on a schedule; they are removed only when their entity is deleted. Values are durations such as 90.00:00:00. Requires the ReadSystem permission.")]
    public static async Task<IReadOnlyList<SettingSummary>> ListSettingsAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("Only return this key: 2 AuditLogRetention, 3 StockEventRetention.")] int? key = null,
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

    [McpServerTool(Name = "fargo_settings_list_event_publication")]
    [Description("List every integration-event routing key and whether future events of that exact type are written to the outbox for RabbitMQ and realtime publication. Domain events are always stored. Requires ReadSystem.")]
    public static async Task<IReadOnlyList<EventPublicationSettingDto>> ListEventPublicationAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);
        return await client.V1.System.Settings.EventPublication.GetAsync(cancellationToken: cancellationToken) ?? [];
    }

    [McpServerTool(Name = "fargo_settings_set_event_publication")]
    [Description("Enable or disable outbox publication for one exact integration-event routing key. This affects future outbox messages only; domain events remain stored and already queued messages remain queued. Requires EditSystem.")]
    public static async Task<string> SetEventPublicationAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The exact event routing key, for example article.created. List valid values with fargo_settings_list_event_publication.")] string eventType,
        [Description("True to publish future events, false to suppress future outbox messages.")] bool isEnabled,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);
        await client.V1.System.Settings.EventPublication[eventType].PutAsync(
            new EventPublicationSetDto { IsEnabled = isEnabled },
            cancellationToken: cancellationToken);
        return $"Event publication for '{eventType}' {(isEnabled ? "enabled" : "disabled")}.";
    }

    [McpServerTool(Name = "fargo_settings_set")]
    [Description("Set or turn off a retention setting. Key 2 AuditLogRetention or 3 StockEventRetention. Days between 1 and 36500; omit days to turn the setting off (keep forever). Stock events of event-tracked articles older than the value are compacted into opening balances, which keeps the stock but loses the per-event detail and the stock before the cutoff. Other kinds of event are removed only when their entity is deleted. When data older than the new value exists, the next run deletes or compacts it and the server refuses unless acknowledgeDataLoss is true: confirm with the user before setting it. Requires the EditSystem permission; the change is audited.")]
    public static async Task<string> SetSettingAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        [Description("The key: 2 AuditLogRetention, 3 StockEventRetention.")] int key,
        [Description("How many days to keep the data. Omit to turn the setting off.")] double? days = null,
        [Description("Confirms that the next retention run deletes or compacts the data older than the new value. Only after the user agreed.")] bool acknowledgeDataLoss = false,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var body = new SettingSetDto
        {
            Value = days is { } d ? TimeSpan.FromDays(d).ToString("c", CultureInfo.InvariantCulture) : null,
            AcknowledgeDataLoss = acknowledgeDataLoss,
        };

        switch (key)
        {
            case 2:
                await client.V1.System.Settings.AuditLogRetention.PutAsync(body, cancellationToken: cancellationToken);
                break;
            case 3:
                await client.V1.System.Settings.StockEventRetention.PutAsync(body, cancellationToken: cancellationToken);
                break;
            default:
                throw new ArgumentException($"Unknown setting key '{key}'. Use 2 (AuditLogRetention) or 3 (StockEventRetention).");
        }

        return days is { } value
            ? $"Setting {key} set to {value.ToString(CultureInfo.InvariantCulture)} days."
            : $"Setting {key} turned off.";
    }
}
