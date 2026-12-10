using Fargo.Cli.Commands.Items;
using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Articles;

public sealed class DisassembleArticleCommand : Command
{
    public DisassembleArticleCommand(FargoApiClient client)
        : base("disassemble", """
            Take whole units of a kit or pack apart into its components.

            The kit is taken from --from and its components are restored in --to, both
            containers. An event-tracked kit records a consumed event for the kit and a
            produced event per component, and is refused when --from holds too few kits.
            For an entity-tracked kit, pass --kit-item once per kit item (exactly
            --quantity of them, all directly in --from), or leave it out to take the
            active kit items that expire soonest. A kit item assembled in Fargo gets its
            consumed component items back, active again; any other kit item gets new
            component items. The kit item is then deleted. Refused when a component
            article is inactive.

            With --enforce-max-mass and --enforce-max-volume the request is refused when
            --to would exceed its maximum mass or volume. Requires the "assemble article"
            permission. Prints the assembly's GUID.

            Example:
              fargo article disassemble 11111111-1111-1111-1111-111111111111 --quantity 1 --from 33333333-3333-3333-3333-333333333333 --to 22222222-2222-2222-2222-222222222222
            """)
    {
        var guidArgument = new Argument<Guid>("guid")
        {
            Description = "The kit or pack article GUID."
        };

        var quantityOption = new Option<double?>("--quantity")
        {
            Description = "Units to take apart. A whole number for an entity-tracked kit.",
            Required = true
        };

        var fromOption = new Option<Guid?>("--from")
        {
            Description = "GUID of the container the kit is taken from.",
            Required = true
        };

        var toOption = new Option<Guid?>("--to")
        {
            Description = "GUID of the container the components are restored in.",
            Required = true
        };

        var kitItemOption = new Option<Guid[]>("--kit-item")
        {
            Description = "Entity-tracked kits only: a kit item to take apart. Repeat the option for each item. Omit it to take the items that expire soonest.",
            AllowMultipleArgumentsPerToken = false
        };

        Add(guidArgument);

        Add(quantityOption);

        Add(fromOption);

        Add(toOption);

        Add(kitItemOption);

        var enforceMaxMassOption = EnforceMaxMassOption.Create();
        Add(enforceMaxMassOption);

        var enforceMaxVolumeOption = EnforceMaxVolumeOption.Create();
        Add(enforceMaxVolumeOption);

        var idempotencyKey = new IdempotencyKeyOption();
        Add(idempotencyKey.Option);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var guid = parseResult.GetValue(guidArgument);
            var quantity = parseResult.GetValue(quantityOption);
            var from = parseResult.GetValue(fromOption);
            var to = parseResult.GetValue(toOption);
            var kitItems = parseResult.GetValue(kitItemOption);

            var dto = new ArticleDisassembleDto
            {
                Quantity = new Scalar { Double = quantity },
                SourceContainerGuid = from,
                DestinationContainerGuid = to,
                KitItemGuids = kitItems is { Length: > 0 } ? [.. kitItems.Select(g => (Guid?)g)] : null,
                EnforceMaxMass = parseResult.GetValue(enforceMaxMassOption),
                EnforceMaxVolume = parseResult.GetValue(enforceMaxVolumeOption)
            };

            var assembly = await client.V1.Articles[guid].Disassemble.PostAsync(dto, idempotencyKey.Configure(parseResult), cancellationToken);

            StatusWriter.Success(
                "Kit disassembled.",
                ("Assembly", assembly?.ToString()),
                ("Article", guid.ToString()),
                ("Quantity", quantity?.ToString()),
                ("From", from?.ToString()),
                ("To", to?.ToString()));

            return 0;
        });
    }
}
