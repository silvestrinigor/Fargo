using Fargo.Cli.Output;
using Fargo.Client;
using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Users;

public sealed class GetUserResolvedAuthorizationCommand : Command
{
    public GetUserResolvedAuthorizationCommand(FargoApiClient client)
        : base("resolved-authorization", "Show a user's direct and effective permissions and partition access.")
    {
        var guidArgument = new Argument<Guid>("guid") { Description = "The user GUID." };
        Add(guidArgument);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var guid = parseResult.GetValue(guidArgument);
            var result = await client.V1.Users[guid].ResolvedAuthorization.GetAsync(cancellationToken: cancellationToken);

            if (result is null)
            {
                Console.Error.WriteLine($"User '{guid}' was not found or is not accessible.");
                return 1;
            }

            Console.WriteLine("Permissions");
            new TableWriter<ResolvedPermissionDto>()
                .Column("PERMISSION", x => EnumFormatting.Format<ActionType>(x.Permission))
                .Column("DIRECT", x => State(x.DirectState))
                .Column("EFFECTIVE", x => State(x.EffectiveState))
                .Column("IMPLICIT", x => x.IsImplicit is true ? "yes" : "no")
                .Write(result.Permissions);

            Console.WriteLine();
            Console.WriteLine("Partition access");
            new TableWriter<ResolvedPartitionAccessDto>()
                .Column("PARTITION", x => x.PartitionGuid?.ToString())
                .Column("DIRECT", x => State(x.DirectState))
                .Column("EFFECTIVE", x => State(x.EffectiveState))
                .Column("ACCESS", x => Access(x.EffectiveAccessType))
                .Column("IMPLICIT", x => x.IsImplicit is true ? "yes" : "no")
                .Column("INHERITED", x => x.IsInherited is true ? "yes" : "no")
                .Write(result.PartitionAccesses);

            return 0;
        });
    }

    private static string State(int? value) => value switch
    {
        1 => "granted",
        2 => "denied",
        _ => "undefined",
    };

    private static string Access(int? value) => value switch
    {
        1 => "read",
        2 => "read-write",
        _ => string.Empty,
    };
}
