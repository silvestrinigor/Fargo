using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

/// <summary>
/// Changes an item's own name and note via <c>PATCH /v1/items/{itemGuid}</c>.
/// </summary>
public sealed class UpdateItemCommand : Command
{
    public UpdateItemCommand(FargoApiClient client)
        : base("update", """
            Change an item's own name and note.

            An option left out leaves that value unchanged; pass an empty string to clear
            it. The name and note are per item, separate from the article's.

            Examples:
              fargo item update --item 11111111-1111-1111-1111-111111111111 --name "Front-desk label printer"
              fargo item update --item 11111111-1111-1111-1111-111111111111 --description "Returned, awaiting inspection"
              fargo item update --item 11111111-1111-1111-1111-111111111111 --name ""
            """)
    {
        var itemOption = new Option<Guid?>("--item")
        {
            Description = "GUID of the item to change.",
            Required = true
        };

        var nameOption = new Option<string?>("--name")
        {
            Description = "The new name, or an empty string to clear it. Left out leaves it unchanged."
        };

        var descriptionOption = new Option<string?>("--description")
        {
            Description = "The new note, or an empty string to clear it. Left out leaves it unchanged."
        };

        Add(itemOption);

        Add(nameOption);

        Add(descriptionOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var item = parseResult.GetValue(itemOption);

            // An option left off the command line yields null (unchanged); --name "" yields an empty string (clear).
            var dto = new ItemUpdateDto
            {
                Name = parseResult.GetValue(nameOption),
                Description = parseResult.GetValue(descriptionOption)
            };

            await client.V1.Items[item!.Value].PatchAsync(dto, cancellationToken: cancellationToken);

            StatusWriter.Success("Item updated.", ("GUID", item?.ToString()));

            return 0;
        });
    }
}
