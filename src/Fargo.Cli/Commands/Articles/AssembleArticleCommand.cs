using Fargo.Cli.Commands.Items;
using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Articles;

public sealed class AssembleArticleCommand : Command
{
    public AssembleArticleCommand(FargoApiClient client)
        : base("assemble", """
            Assemble units of a kit or pack from its components.

            The components are taken from --from and the kit is placed in --to, both
            containers. An event-tracked kit records a consumed stock event per
            component and a produced event for the kit, and is refused when --from holds
            too little of a component. An entity-tracked kit creates one kit item per
            unit and consumes the component items into it: pass --component-item once
            per item (exactly the number each component needs, all directly in --from),
            or leave it out to take the active items that expire soonest. A consumed
            item lives inside its kit item, counts as no stock and cannot change until
            the kit is disassembled.

            --produced-at and --partition apply to the new kit items of an entity-tracked
            kit. With --enforce-max-mass and --enforce-max-volume the request is refused
            when --to would exceed its maximum mass or volume. Requires the "assemble
            article" permission. Prints the assembly's GUID.

            Example:
              fargo article assemble 11111111-1111-1111-1111-111111111111 --quantity 2 --from 22222222-2222-2222-2222-222222222222 --to 33333333-3333-3333-3333-333333333333
            """)
    {
        var guidArgument = new Argument<Guid>("guid")
        {
            Description = "The kit or pack article GUID."
        };

        var quantityOption = new Option<double?>("--quantity")
        {
            Description = "Units to build. A whole number for an entity-tracked kit.",
            Required = true
        };

        var fromOption = new Option<Guid?>("--from")
        {
            Description = "GUID of the container the components are taken from.",
            Required = true
        };

        var toOption = new Option<Guid?>("--to")
        {
            Description = "GUID of the container the kit is placed in.",
            Required = true
        };

        var componentItemOption = new Option<Guid[]>("--component-item")
        {
            Description = "Entity-tracked kits only: a component item to consume. Repeat the option for each item. Omit it to take the items that expire soonest.",
            AllowMultipleArgumentsPerToken = false
        };

        var producedAtOption = new Option<DateTimeOffset?>("--produced-at")
        {
            Description = "Entity-tracked kits only: when the kit items were produced (ISO 8601 UTC). Their expiry is this instant plus the shelf life of the kit article."
        };

        var partitionOption = new Option<Guid[]>("--partition")
        {
            Description = "Entity-tracked kits only: a partition GUID for the kit items. Repeat the option for each partition.",
            AllowMultipleArgumentsPerToken = false
        };

        Add(guidArgument);

        Add(quantityOption);

        Add(fromOption);

        Add(toOption);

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
            var guid = parseResult.GetValue(guidArgument);
            var quantity = parseResult.GetValue(quantityOption);
            var from = parseResult.GetValue(fromOption);
            var to = parseResult.GetValue(toOption);
            var componentItems = parseResult.GetValue(componentItemOption);
            var partitions = parseResult.GetValue(partitionOption);

            var dto = new ArticleAssembleDto
            {
                Quantity = new Scalar { Double = quantity },
                SourceContainerGuid = from,
                DestinationContainerGuid = to,
                ComponentItemGuids = componentItems is { Length: > 0 } ? [.. componentItems.Select(g => (Guid?)g)] : null,
                ProducedAt = parseResult.GetValue(producedAtOption),
                PartitionsToAdd = partitions is { Length: > 0 } ? [.. partitions.Select(g => (Guid?)g)] : null,
                EnforceMaxMass = parseResult.GetValue(enforceMaxMassOption),
                EnforceMaxVolume = parseResult.GetValue(enforceMaxVolumeOption)
            };

            var assembly = await client.V1.Articles[guid].Assemble.PostAsync(dto, idempotencyKey.Configure(parseResult), cancellationToken);

            StatusWriter.Success(
                "Kit assembled.",
                ("Assembly", assembly?.ToString()),
                ("Article", guid.ToString()),
                ("Quantity", quantity?.ToString()),
                ("From", from?.ToString()),
                ("To", to?.ToString()));

            return 0;
        });
    }
}
