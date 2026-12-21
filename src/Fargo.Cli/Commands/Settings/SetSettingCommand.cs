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

            event-retention says how long events are kept, for every kind of event or,
            with --scope, for one kind (article, user, user-group, service-account,
            partition, container: the item events). audit-log-retention says how long audit logs
            are kept. Values are between 1 and 36500 days. The maintenance service
            applies them about once an hour.

            Stock events of event-tracked articles are not deleted: they are compacted
            into one opening balance per container, which keeps the stock but loses
            who moved what before the cutoff. Stock at an earlier instant can no longer
            be asked for.

            When data older than the new value exists, the next run deletes it, so the
            server refuses the change unless --acknowledge-data-loss is given. Requires
            the "edit settings" permission; the change is audited.

            Examples:
              fargo setting set event-retention --days 365
              fargo setting set event-retention --scope article --days 90 --acknowledge-data-loss
              fargo setting set audit-log-retention --days 730
              fargo setting set event-retention --scope article --off
            """)
    {
        var keyArgument = new Argument<string>("key")
        {
            Description = "event-retention or audit-log-retention (or its number, see 'fargo metadata setting-keys')."
        };

        var scopeOption = new Option<string?>("--scope")
        {
            Description = "For event-retention, the kind of event it applies to (see 'fargo metadata event-types'). Omit for every kind."
        };

        var daysOption = new Option<double?>("--days")
        {
            Description = "How many days to keep the data."
        };

        var offOption = new Option<bool>("--off")
        {
            Description = "Turn the setting off: keep the data forever, or use the general value again for a scope."
        };

        var acknowledgeOption = new Option<bool>("--acknowledge-data-loss")
        {
            Description = "Confirm that the next retention run deletes the data older than the new value."
        };

        Add(keyArgument);

        Add(scopeOption);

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

            if (result.GetValue(scopeOption) is { Length: > 0 } scope && !SettingKeys.TryParseScope(scope, out _, out var scopeError))
            {
                result.AddError(scopeError);
            }
        });

        SetAction(async (parseResult, cancellationToken) =>
        {
            var key = SettingKeys.Parse(parseResult.GetValue(keyArgument)!);
            var scope = parseResult.GetValue(scopeOption);
            var days = parseResult.GetValue(daysOption);

            await client.V1.System.Settings[key].PutAsync(
                new SettingSetDto
                {
                    Scope = string.IsNullOrWhiteSpace(scope) ? null : SettingKeys.ParseScope(scope),
                    Value = days is { } d ? TimeSpan.FromDays(d).ToString("c", CultureInfo.InvariantCulture) : null,
                    AcknowledgeDataLoss = parseResult.GetValue(acknowledgeOption),
                },
                cancellationToken: cancellationToken);

            var name = EnumFormatting.Format<SettingKey>(key) ?? key.ToString(CultureInfo.InvariantCulture);

            StatusWriter.Success(
                days is null ? "Setting turned off." : "Setting updated.",
                ("KEY", name),
                ("SCOPE", string.IsNullOrWhiteSpace(scope) ? "(all events)" : scope),
                ("VALUE", days is { } value ? $"{value.ToString("0.##", CultureInfo.InvariantCulture)} days" : "off"));

            return 0;
        });
    }
}
