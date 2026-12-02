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

            Examples:
              fargo item create --article 11111111-1111-1111-1111-111111111111
              fargo item create --article 11111111-1111-1111-1111-111111111111 --container 22222222-2222-2222-2222-222222222222
              fargo item create --article 11111111-1111-1111-1111-111111111111 --container 22222222-2222-2222-2222-222222222222 --enforce-max-mass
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

        var idempotencyKey = new IdempotencyKeyOption();

        Add(articleOption);
        Add(containerOption);
        Add(partitionsOption);

        var enforceMaxMassOption = EnforceMaxMassOption.Create();
        Add(enforceMaxMassOption);

        var enforceMaxAreaOption = EnforceMaxAreaOption.Create();
        Add(enforceMaxAreaOption);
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
                EnforceMaxArea = parseResult.GetValue(enforceMaxAreaOption)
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
