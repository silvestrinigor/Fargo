using Fargo.Client;
using System.CommandLine;

namespace Fargo.Cli.Commands.Assemblies;

public sealed class AssembliesCommand : Command
{
    public AssembliesCommand(FargoApiClient client)
        : base("assembly", "Query assemblies - the record of each kit or pack assemble and disassemble operation. Create them with 'article assemble' and 'article disassemble'.")
    {
        Add(new ListAssembliesCommand(client));

        Add(new GetAssemblyCommand(client));
    }
}
