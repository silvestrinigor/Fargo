using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

public sealed class AssembleItemCommand : Command
{
    public AssembleItemCommand(FargoApiClient client)
        : base("assemble", """
            Assemble one entity-tracked kit or pack item from its component items.

            Pass --component-item once per item: exactly the set the kit definition
            requires, with, for each component article, as many items as the kit needs,
            no duplicates and nothing extra. Every component must be active and sit
            directly inside one and the same container; the new kit item is created in
            that container. Each component is consumed into the kit item, where it counts
            as no stock and cannot change until the kit is disassembled.

            --produced-at and --partition apply to the new kit item. With
            --enforce-max-mass and --enforce-max-volume the request is refused when the
            container would exceed its maximum once the kit replaces its components. An
            event-tracked kit is assembled with "fargo item article-event assemble"
            instead. Requires the "assemble article" permission. Prints the new kit
            item's GUID.

            Example:
              fargo item assemble --kit 11111111-1111-1111-1111-111111111111 --component-item 22222222-2222-2222-2222-222222222222 --component-item 33333333-3333-3333-3333-333333333333
            """)
    {
        var kitOption = new Option<Guid?>("--kit")
        {
            Description = "GUID of the entity-tracked kit or pack article to build.",
            Required = true
        };

        var componentItemOption = new Option<Guid[]>("--component-item")
        {
            Description = "A component item to consume. Repeat the option for each item the kit needs.",
            Required = true,
            AllowMultipleArgumentsPerToken = false
        };

        var producedAtOption = new Option<DateTimeOffset?>("--produced-at")
        {
            Description = "When the kit item was produced (ISO 8601 UTC). Its expiry is this instant plus the shelf life of the kit article."
        };

        var partitionOption = new Option<Guid[]>("--partition")
        {
            Description = "A partition GUID for the new kit item. Repeat the option for each partition.",
            AllowMultipleArgumentsPerToken = false
        };

        Add(kitOption);

        Add(componentItemOption);

        Add(producedAtOption);

        Add(partitionOption);

        var enforceMaxMassOption = EnforceMaxMassOption.Create();
        Add(enforceMaxMassOption);

        var enforceMaxVolumeOption = EnforceMaxVolumeOption.Create();
        Add(enforceMaxVolumeOption);

        var idempotencyKey = new IdempotencyKeyOption();
        Add(idempotencyKey.Option);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var kit = parseResult.GetValue(kitOption);
            var componentItems = parseResult.GetValue(componentItemOption);
            var partitions = parseResult.GetValue(partitionOption);

            var dto = new ItemAssembleDto
            {
                KitArticleGuid = kit,
                ComponentItemGuids = componentItems is { Length: > 0 } ? [.. componentItems.Select(g => (Guid?)g)] : [],
                ProducedAt = parseResult.GetValue(producedAtOption),
                PartitionsToAdd = partitions is { Length: > 0 } ? [.. partitions.Select(g => (Guid?)g)] : null,
                EnforceMaxMass = parseResult.GetValue(enforceMaxMassOption),
                EnforceMaxVolume = parseResult.GetValue(enforceMaxVolumeOption)
            };

            var kitItem = await client.V1.Items.Assemble.PostAsync(dto, idempotencyKey.Configure(parseResult), cancellationToken);

            StatusWriter.Success(
                "Kit assembled.",
                ("Kit item", kitItem?.ToString()),
                ("Kit article", kit?.ToString()),
                ("Components", componentItems is null ? "0" : componentItems.Length.ToString()));

            return 0;
        });
    }
}
