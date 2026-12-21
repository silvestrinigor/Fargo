using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;
using System.Globalization;

namespace Fargo.Cli.Commands.Settings;

public sealed class ListSettingsCommand : Command
{
    public ListSettingsCommand(FargoApiClient client)
        : base("list", """
            List the settings that are set, as a table.

            A key with no entry is off: nothing is deleted. event-retention can have a
            general value (no scope) and one value per event type; the scoped value
            wins. audit-log-retention takes no scope. Requires the "read settings"
            permission.

            Examples:
              fargo setting list
              fargo setting list --key event-retention
            """)
    {
        var keyOption = new Option<string?>("--key")
        {
            Description = "Only show this key: event-retention or audit-log-retention (or its number)."
        };

        Add(keyOption);

        Validators.Add(result =>
        {
            if (result.GetValue(keyOption) is { Length: > 0 } key && !SettingKeys.TryParse(key, out _, out var error))
            {
                result.AddError(error);
            }
        });

        SetAction(async (parseResult, cancellationToken) =>
        {
            var key = parseResult.GetValue(keyOption);

            var settings = await client.V1.System.Settings.GetAsync(request =>
            {
                if (!string.IsNullOrWhiteSpace(key))
                {
                    request.QueryParameters.Key = SettingKeys.Parse(key);
                }
            }, cancellationToken);

            new TableWriter<SettingDto>()
                .Column("KEY", s => EnumFormatting.Format<SettingKey>(s.Key))
                .Column("SCOPE", s => s.Scope is null ? "(all events)" : EnumFormatting.Format<EventType>(s.Scope))
                .Column("VALUE", s => FormatDuration(s.Value))
                .Column("UPDATED AT", s => s.UpdatedAt?.ToString("u"))
                .Column("UPDATED BY", s => s.UpdatedByActorGuid?.ToString())
                .EmptyMessage("No settings are set: events and audit logs are kept forever.")
                .Write(settings);

            return 0;
        });
    }

    private static string? FormatDuration(string? value)
        => TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out var duration)
            ? $"{duration.TotalDays.ToString("0.##", CultureInfo.InvariantCulture)} days"
            : value;
}
