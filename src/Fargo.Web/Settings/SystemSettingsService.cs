using Fargo.Client.Models;
using Fargo.Web.Authentication;
using System.Globalization;

namespace Fargo.Web.Settings;

public sealed class SystemSettingsService(CurrentUserApi api)
{
    public async Task<SystemSettingsData> GetAsync(CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();
        var retentions = await client.V1.System.Settings.GetAsync(cancellationToken: cancellationToken) ?? [];
        var publication = await client.V1.System.Settings.EventPublication.GetAsync(cancellationToken: cancellationToken) ?? [];

        RetentionSetting Retention(int key)
        {
            var value = retentions.SingleOrDefault(x => x.Key == key);
            return new RetentionSetting(
                key,
                ParseDays(value?.Value),
                value?.UpdatedAt,
                value?.UpdatedByActorGuid);
        }

        return new SystemSettingsData(
            Retention(2),
            Retention(3),
            [.. publication
                .Where(x => !string.IsNullOrWhiteSpace(x.EventType))
                .Select(x => new EventPublicationRow(
                    x.EventType!, x.IsEnabled ?? true, x.UpdatedAt, x.UpdatedByActorGuid))]);
    }

    public async Task SetAuditLogRetentionAsync(
        double? days, bool acknowledgeDataLoss, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();
        await client.V1.System.Settings.AuditLogRetention.PutAsync(
            Body(days, acknowledgeDataLoss), cancellationToken: cancellationToken);
    }

    public async Task SetStockEventRetentionAsync(
        double? days, bool acknowledgeDataLoss, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();
        await client.V1.System.Settings.StockEventRetention.PutAsync(
            Body(days, acknowledgeDataLoss), cancellationToken: cancellationToken);
    }

    public async Task SetEventPublicationAsync(
        string eventType, bool isEnabled, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();
        await client.V1.System.Settings.EventPublication[eventType].PutAsync(
            new EventPublicationSetDto { IsEnabled = isEnabled }, cancellationToken: cancellationToken);
    }

    private static SettingSetDto Body(double? days, bool acknowledgeDataLoss)
        => new()
        {
            Value = days is { } value
                ? TimeSpan.FromDays(value).ToString("c", CultureInfo.InvariantCulture)
                : null,
            AcknowledgeDataLoss = acknowledgeDataLoss,
        };

    private static double? ParseDays(string? value)
        => TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out var duration)
            ? duration.TotalDays
            : null;
}
