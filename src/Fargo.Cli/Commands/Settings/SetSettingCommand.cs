using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;
using System.Globalization;

namespace Fargo.Cli.Commands.Settings;

public sealed class SetSettingCommand : Command
{
    public SetSettingCommand(FargoApiClient client)
        : base("set", """
            Set or turn off a retention setting.

            stock-event-retention says how long the stock events of event-tracked
            articles are kept before they are compacted into opening balances.
            audit-log-retention says how long audit logs are kept. Values are between 1
            and 36500 days. Other kinds of event are not kept on a schedule; they are
            removed only when their entity is deleted. The maintenance service applies
            the settings about once an hour.

            Compacting keeps the stock but loses who moved what before the cutoff, and
            the stock at an earlier instant can no longer be asked for.

            When data older than the new value exists, the next run deletes (or
            compacts) it, so the server refuses the change unless --acknowledge-data-loss
            is given. Requires the "edit system" permission; the change is audited.

            Examples:
              fargo setting set stock-event-retention --days 365
              fargo setting set audit-log-retention --days 730 --acknowledge-data-loss
              fargo setting set stock-event-retention --off
            """)
    {
        var keyArgument = new Argument<string>("key")
        {
            Description = "stock-event-retention or audit-log-retention (or its number, see 'fargo metadata setting-keys')."
        };

        var daysOption = new Option<double?>("--days")
        {
            Description = "How many days to keep the data."
        };

        var offOption = new Option<bool>("--off")
        {
            Description = "Turn the setting off: keep the data forever."
        };

        var acknowledgeOption = new Option<bool>("--acknowledge-data-loss")
        {
            Description = "Confirm that the next retention run deletes or compacts the data older than the new value."
        };

        Add(keyArgument);

        Add(daysOption);

        Add(offOption);

        Add(acknowledgeOption);

        Validators.Add(result =>
        {
            var hasDays = result.GetValue(daysOption) is not null;
            var off = result.GetValue(offOption);

            if (hasDays == off)
            {
                result.AddError("Give either --days or --off.");
            }

            if (!SettingKeys.TryParse(result.GetValue(keyArgument), out _, out var keyError))
            {
                result.AddError(keyError);
            }
        });

        SetAction(async (parseResult, cancellationToken) =>
        {
            var key = (SettingKey)SettingKeys.Parse(parseResult.GetValue(keyArgument)!);
            var days = parseResult.GetValue(daysOption);

            var body = new SettingSetDto
            {
                Value = days is { } d ? TimeSpan.FromDays(d).ToString("c", CultureInfo.InvariantCulture) : null,
                AcknowledgeDataLoss = parseResult.GetValue(acknowledgeOption),
            };

            switch (key)
            {
                case SettingKey.AuditLogRetention:
                    await client.V1.System.Settings.AuditLogRetention.PutAsync(body, cancellationToken: cancellationToken);
                    break;
                case SettingKey.StockEventRetention:
                    await client.V1.System.Settings.StockEventRetention.PutAsync(body, cancellationToken: cancellationToken);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown setting key '{key}'.");
            }

            StatusWriter.Success(
                days is null ? "Setting turned off." : "Setting updated.",
                ("KEY", EnumFormatting.Format<SettingKey>(key) ?? key.ToString()),
                ("VALUE", days is { } value ? $"{value.ToString("0.##", CultureInfo.InvariantCulture)} days" : "off"));

            return 0;
        });
    }
}
