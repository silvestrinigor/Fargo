using Fargo.Cli.Output;
using Fargo.Client;
using System.CommandLine;

namespace Fargo.Cli.Commands.Assemblies;

public sealed class GetAssemblyCommand : Command
{
    public GetAssemblyCommand(FargoApiClient client)
        : base("get", """
            Show a single assembly or disassembly operation.

            The stock events and items it recorded carry its GUID as their operation.
            Requires the "read article item events" permission.

            Example:
              fargo assembly get 44444444-4444-4444-4444-444444444444
            """)
    {
        var guidArgument = new Argument<Guid>("guid")
        {
            Description = "The assembly GUID."
        };

        Add(guidArgument);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var guid = parseResult.GetValue(guidArgument);

            var assembly = await client.V1.Assemblies[guid].GetAsync(cancellationToken: cancellationToken);

            if (assembly is null)
            {
                Console.Error.WriteLine("Assembly not found.");
                return 1;
            }

            new DetailWriter()
                .Title("Assembly")
                .Field("GUID", assembly.Guid)
                .Field("Direction", EnumFormatting.Format<AssemblyDirection>(assembly.Direction))
                .Field("Article", assembly.ArticleGuid)
                .Field("Quantity", assembly.Quantity?.Double)
                .Field("From", assembly.SourceContainerGuid)
                .Field("To", assembly.DestinationContainerGuid)
                .Field("Occurred at", assembly.OccurredAt?.ToString("u"))
                .Field("Actor", assembly.ActorGuid)
                .Write();

            return 0;
        });
    }
}
