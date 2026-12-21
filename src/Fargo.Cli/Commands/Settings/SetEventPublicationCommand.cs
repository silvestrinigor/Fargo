using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Settings;

public sealed class SetEventPublicationCommand : Command
{
    public SetEventPublicationCommand(FargoApiClient client)
        : base("set-event-publication", "Enable or disable outbox publication for one exact integration event type.")
    {
        var eventTypeArgument = new Argument<string>("event-type")
        {
            Description = "The exact routing key, for example article.created."
        };
        var enabledOption = new Option<bool>("--enabled")
        {
            Description = "Publish future events of this type."
        };
        var disabledOption = new Option<bool>("--disabled")
        {
            Description = "Do not publish future events of this type. Stored domain events are unaffected."
        };

        Add(eventTypeArgument);
        Add(enabledOption);
        Add(disabledOption);

        Validators.Add(result =>
        {
            if (result.GetValue(enabledOption) == result.GetValue(disabledOption))
            {
                result.AddError("Give either --enabled or --disabled.");
            }
        });

        SetAction(async (parseResult, cancellationToken) =>
        {
            var eventType = parseResult.GetValue(eventTypeArgument)!;
            var enabled = parseResult.GetValue(enabledOption);

            await client.V1.System.Settings.EventPublication[eventType].PutAsync(
                new EventPublicationSetDto { IsEnabled = enabled },
                cancellationToken: cancellationToken);

            StatusWriter.Success(
                enabled ? "Event publication enabled." : "Event publication disabled.",
                ("EVENT TYPE", eventType));
            return 0;
        });
    }
}
