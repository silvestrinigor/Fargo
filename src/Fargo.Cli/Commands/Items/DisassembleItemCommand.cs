using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

public sealed class DisassembleItemCommand : Command
{
    public DisassembleItemCommand(FargoApiClient client)
        : base("disassemble", """
            Take one entity-tracked kit or pack item apart into its components.

            The kit item must be active and sit directly inside a container; its
            components, restored or new, are placed in that same container and the kit
            item is deleted. A kit item assembled in Fargo gets its consumed component
            items back, active again; any other kit item (one received as a finished
            kit, for example) gets new component items, so the component articles must be
            active.

            With --enforce-max-mass and --enforce-max-volume the request is refused when
            the container would exceed its maximum once the components replace the kit. An
            event-tracked kit is disassembled with "fargo item article-event disassemble"
            instead. Requires the "assemble article" permission. Prints the component
            item GUIDs.

            Example:
              fargo item disassemble --kit-item 11111111-1111-1111-1111-111111111111
            """)
    {
        var kitItemOption = new Option<Guid?>("--kit-item")
        {
            Description = "GUID of the active, entity-tracked kit or pack item to take apart.",
            Required = true
        };

        Add(kitItemOption);

        var enforceMaxMassOption = EnforceMaxMassOption.Create();
        Add(enforceMaxMassOption);

        var enforceMaxVolumeOption = EnforceMaxVolumeOption.Create();
        Add(enforceMaxVolumeOption);

        var idempotencyKey = new IdempotencyKeyOption();
        Add(idempotencyKey.Option);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var kitItem = parseResult.GetValue(kitItemOption);

            var dto = new ItemDisassembleDto
            {
                KitItemGuid = kitItem,
                EnforceMaxMass = parseResult.GetValue(enforceMaxMassOption),
                EnforceMaxVolume = parseResult.GetValue(enforceMaxVolumeOption)
            };

            var components = await client.V1.Items.Disassemble.PostAsync(dto, idempotencyKey.Configure(parseResult), cancellationToken);

            StatusWriter.Success(
                "Kit disassembled.",
                ("Kit item", kitItem?.ToString()),
                ("Components", components is null ? "0" : string.Join(", ", components.Select(g => g?.ToString()))));

            return 0;
        });
    }
}
