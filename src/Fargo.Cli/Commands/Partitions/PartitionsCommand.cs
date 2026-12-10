using Fargo.Client;
using System.CommandLine;

namespace Fargo.Cli.Commands.Partitions;

public sealed class PartitionsCommand : Command
{
    public PartitionsCommand(FargoApiClient client)
        : base("partition", "Manage partitions - the hierarchy used to scope and group data.")
    {
        Add(new ListPartitionsCommand(client));

        Add(new TreePartitionsCommand(client));

        Add(new GetPartitionCommand(client));

        Add(new CreatePartitionCommand(client));

        Add(new UpdatePartitionCommand(client));

        Add(new SetPartitionParentCommand(client));

        Add(new ListPartitionEventsCommand(client));

        Add(new DeletePartitionCommand(client));
    }
}
