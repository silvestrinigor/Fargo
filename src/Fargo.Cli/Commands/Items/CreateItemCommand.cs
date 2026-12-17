using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

public sealed class CreateItemCommand : Command
{
    public CreateItemCommand(FargoApiClient client)
        : base("create", """
            Create a new item (an instance of an article).

            --produced-at gives the date the unit was produced, which is not the time it is
            created here: the shelf life of its article counts from it. Without it the
            item does not expire, and it cannot be given afterwards. It cannot be in the
            future. --produced-now says the unit was produced when the item is created, and
            uses the instant of the creation; it cannot be combined with --produced-at.

            Examples:
              fargo item create --article 11111111-1111-1111-1111-111111111111
              fargo item create --article 11111111-1111-1111-1111-111111111111 --container 22222222-2222-2222-2222-222222222222
              fargo item create --article 11111111-1111-1111-1111-111111111111 --container 22222222-2222-2222-2222-222222222222 --enforce-max-mass
              fargo item create --article 11111111-1111-1111-1111-111111111111 --produced-at 2026-03-01T00:00:00Z
              fargo item create --article 11111111-1111-1111-1111-111111111111 --produced-now
              fargo item create --article 11111111-1111-1111-1111-111111111111 --idempotency-key 3f2b8c1e-9d4a-4b7e-8c2f-1a5d6e7f8091
            """)
    {
        var articleOption = new Option<Guid?>("--article")
        {
            Description = "GUID of the article this item is an instance of."
        };

        var containerOption = new Option<Guid?>("--container")
        {
            Description = "GUID of the parent container item."
        };

        var partitionsOption = new Option<Guid[]?>("--partitions")
        {
            Description = "Partition GUIDs to associate (space-separated).",
            AllowMultipleArgumentsPerToken = true
        };

        var producedAtOption = new Option<DateTimeOffset?>("--produced-at")
        {
            Description = "When the unit was produced (ISO 8601 UTC, e.g. 2026-03-01T00:00:00Z). The shelf life of the article counts from it. Optional; it cannot be in the future."
        };

        var producedNowOption = new Option<bool>("--produced-now")
        {
            Description = "The unit was produced when the item is created: its production date is the instant of the creation. Off by default. Cannot be combined with --produced-at."
        };

        var nameOption = new Option<string?>("--name")
        {
            Description = "An optional name for this individual unit, separate from the article name."
        };

        var descriptionOption = new Option<string?>("--description")
        {
            Description = "An optional note for this individual unit."
        };

        var idempotencyKey = new IdempotencyKeyOption();

        Add(articleOption);

        Add(producedAtOption);

        Add(producedNowOption);

        Add(nameOption);

        Add(descriptionOption);

        Add(containerOption);

        Add(partitionsOption);

        var enforceMaxMassOption = EnforceMaxMassOption.Create();
        Add(enforceMaxMassOption);

        var enforceMaxVolumeOption = EnforceMaxVolumeOption.Create();
        Add(enforceMaxVolumeOption);

        Add(idempotencyKey.Option);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var article = parseResult.GetValue(articleOption);
            var container = parseResult.GetValue(containerOption);
            var partitions = parseResult.GetValue(partitionsOption);

            var dto = new ItemCreateDto
            {
                ArticleGuid = article,
                ParentItemContainerGuid = container,
                PartitionsToAdd = partitions?.Select(g => (Guid?)g).ToList(),
                EnforceMaxMass = parseResult.GetValue(enforceMaxMassOption),
                EnforceMaxVolume = parseResult.GetValue(enforceMaxVolumeOption),
                ProducedAt = parseResult.GetValue(producedAtOption),
                ProducedNow = parseResult.GetValue(producedNowOption),
                Name = parseResult.GetValue(nameOption),
                Description = parseResult.GetValue(descriptionOption)
            };

            var guid = await client.V1.Items.PostAsync(dto, idempotencyKey.Configure(parseResult), cancellationToken);

            StatusWriter.Success(
                "Item created.",
                ("GUID", guid?.ToString()),
                ("Article", article?.ToString()));

            return 0;
        });
    }
}
