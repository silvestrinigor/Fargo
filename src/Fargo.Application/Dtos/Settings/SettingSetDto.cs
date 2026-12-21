namespace Fargo.Application.Dtos.Settings;

/// <param name="Value">
/// How long to keep the data, between 1 and 36500 days. <see langword="null"/> turns the setting off, so the data is
/// kept forever.
/// </param>
/// <param name="AcknowledgeDataLoss">
/// Must be <see langword="true"/> when data older than the new value exists, because the next retention run deletes it
/// (stock events are compacted into opening balances, so their detail is lost but not the stock).
/// </param>
public sealed record SettingSetDto(
    TimeSpan? Value = null,
    bool AcknowledgeDataLoss = false
);
